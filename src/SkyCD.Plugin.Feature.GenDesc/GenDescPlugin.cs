using SkyCD.SDK.UI;
using System.Linq;
using System;
using SkyCD.SDK.Database.PluginData;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.GenDesc.Configuration;
using SkyCD.Plugin.Feature.GenDesc.Exceptions;
using SkyCD.Plugin.Feature.GenDesc.Localization;
using SkyCD.Plugin.Feature.GenDesc.Models;
using SkyCD.Plugin.Feature.GenDesc.Parsing;
using SkyCD.Plugin.Feature.GenDesc.Rendering;
using SkyCD.Plugin.Feature.GenDesc.ViewModels;
using SkyCD.Plugin.Feature.GenDesc.Views;

using SkyCD.SDK.UI.Menu;
using Avalonia.Controls;
using SkyCD.UI.Dialogs;
using SkyCD.SDK.Localization;
using SkyCD.SDK.UI.Configuration;
using SkyCD.UI.Localization;

namespace SkyCD.Plugin.Feature.GenDesc;

/// <summary>
/// Generates .nfo files and torrent-site descriptions from editable templates. The two File-menu commands are
/// enabled only for one selected catalog file; template variables are the stored properties of that catalog
/// entry, read through the injected catalog service. The template editors live in the Options dialog as two
/// pages, one per output kind.
/// </summary>
public sealed class GenDescPlugin :
    IMenuPluginCapability,
    IDisposable
{
    private string GetText(string key) => translationService?.Get(key) ?? GenDescKeys.Text.Get(key);

    private string FormatText(string key, params object[] arguments) =>
        translationService?.Format(key, arguments) ?? GenDescKeys.Text.Format(key, arguments);
    internal Func<string, double, double, Func<Action, Control>, Task> ShowContentAsync { get; init; } = ContentDialog.ShowAsync;
    private readonly IUserInterfaceService? hostApi;

    public GenDescPlugin(ITranslationService? registry = null,
        IPluginDatabaseService? database = null, IUserInterfaceService? hostApi = null)
    {
        registry?.RegisterCatalog(Catalogs);
        this.hostApi = hostApi;
        translationService = registry;
        if (database is not null)
        {
            storage = database.GetSettingsCollection<GenDescSettings, string>();
            OnSettingsChanged(this, storage.Get());
            storage.Changed += OnSettingsChanged;
        }
    }

    private const string NfoCommandId = "skycd.gendesc.nfo";
    private const string DescriptionCommandId = "skycd.gendesc.description";
    private const string FileMenuLocation = "File";

    private static readonly EmbeddedTranslationCatalog Catalogs =
        new(typeof(GenDescPlugin).Assembly, "SkyCD.Plugin.Feature.GenDesc.Translations.");

    private readonly ITranslationService? translationService;
    private volatile string? translatorId;
    private readonly SkyCD.SDK.Database.PluginData.IPluginSettingsCollection<GenDescSettings, string>? storage;

    private void OnSettingsChanged(object? sender, GenDescSettings settings) => translatorId = settings.AutomaticTranslator;
    public void Dispose()
    {
        if (storage is not null) storage.Changed -= OnSettingsChanged;
    }

    /// <summary>Overrides the user template directory in tests; production uses the shared default.</summary>
    internal string? TemplateDirectory { get; set; }

    /// <inheritdoc />
    public IReadOnlyCollection<IPositionedMenuItem> MenuContributions =>
    [
        CreateItem(NfoCommandId, GetText(GenDescKeys.GenerateNfo), 10),
        CreateItem(DescriptionCommandId, GetText(GenDescKeys.GenerateDescription), 20)
    ];

    private PluginMenuItem CreateItem(string id, string title, int order) =>
        new(id, title, FileMenuLocation, order)
        {
            Enabled = (_, selection) => Task.FromResult(selection.ToArray() is [{ Kind: CatalogItemKind.File }]),
            Run = (active, selection, token) => ExecuteAsync(id, active, selection, token)
        };

    /// <inheritdoc />
    private async Task ExecuteAsync(string commandId, ICatalog activeCatalog, IReadOnlyCollection<CatalogItem> selection, CancellationToken cancellationToken)
    {
        var entryId = selection.Count == 1 ? selection.Single().Id : null;
        if (entryId is null)
        {
            await NotifyAsync(GetText(GenDescKeys.NoSelection), cancellationToken);
            return;
        }

        CatalogItem? record;
        try
        {
            record = await activeCatalog.Items.FindByIdAsync(entryId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await NotifyAsync(FormatText(GenDescKeys.GenerationFailed,
                exception.Message), cancellationToken);
            return;
        }

        if (record is not { Kind: CatalogItemKind.File })
        {
            await NotifyAsync(GetText(GenDescKeys.FileUnavailable), cancellationToken);
            return;
        }

        var entry = GenDescEntryContext.FromRecord(record);
        var kind = string.Equals(commandId, NfoCommandId, StringComparison.OrdinalIgnoreCase)
            ? TemplateInfo.NfoKind
            : TemplateInfo.DescriptionKind;
        GenDescResult result;
        try
        {
            var renderer = new GenDescRenderer(GenDescTemplatePaths.LoadAndSeed(TemplateDirectory),
                translationService, translatorId);
            result = await renderer.RenderAsync(entry, kind, null, null, cancellationToken);
        }
        catch (Exception exception) when (exception is GenDescGenerationException or TemplateSyntaxException
                                              or IOException or UnauthorizedAccessException)
        {
            await NotifyAsync(FormatText(GenDescKeys.GenerationFailed,
                GenDescKeys.DescribeException(exception)), cancellationToken);
            return;
        }

        if (kind == TemplateInfo.NfoKind)
        {
            await SaveNfoAsync(entry, result, cancellationToken);
        }
        else
        {
            await ShowDescriptionAsync(entry, result);
        }
    }

    private async Task SaveNfoAsync(GenDescEntryContext entry, GenDescResult result,
        CancellationToken cancellationToken)
    {
        var title = GetText(GenDescKeys.SaveNfoTitle) + " - " + entry.FileName;
        var suggestedName = Path.GetFileNameWithoutExtension(entry.FileName) + ".nfo";
        var viewModel = new NfoSaveDialogViewModel(title, suggestedName, result.Text,
            path => NotifyAsync(FormatText(GenDescKeys.NfoSaved, path),
                cancellationToken));
        await ShowContentAsync(title, 520, 240,
            close => new NfoSaveDialogView(viewModel, close));
    }

    private async Task ShowDescriptionAsync(GenDescEntryContext entry, GenDescResult result)
    {
        var title = GetText(GenDescKeys.DescriptionTitle) + " - " + entry.FileName;
        await ShowContentAsync(title, 640, 520,
            close => new DescriptionDialogView(title, result.Text, close));
    }

    private Task NotifyAsync(string message, CancellationToken cancellationToken) =>
        hostApi?.NotifyAsync(message, cancellationToken) ?? Task.CompletedTask;
}
