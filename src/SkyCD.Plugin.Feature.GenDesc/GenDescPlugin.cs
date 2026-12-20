using System;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Models;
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
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.Menu;
using Avalonia.Controls;
using SkyCD.UI.Dialogs;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Capabilities.Configuration;
using SkyCD.SDK.Services;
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
    private readonly ICatalogCollection? catalogService;

    public GenDescPlugin(ITranslationService? registry = null,
        ICatalogCollection? catalogService = null, IPluginDatabaseService? database = null)
    {
        registry?.RegisterCatalog(Catalogs);
        this.catalogService = catalogService;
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
    private readonly SkyCD.SDK.Collections.IPluginSettingsCollection<GenDescSettings, string>? storage;

    private void OnSettingsChanged(object? sender, GenDescSettings settings) => translatorId = settings.AutomaticTranslator;
    public void Dispose()
    {
        if (storage is not null) storage.Changed -= OnSettingsChanged;
    }

    /// <summary>Overrides the user template directory in tests; production uses the shared default.</summary>
    internal string? TemplateDirectory { get; set; }

    /// <inheritdoc />
    public IReadOnlyCollection<MenuContribution> MenuContributions =>
    [
        new(NfoCommandId, GetText(GenDescKeys.GenerateNfo), FileMenuLocation, 10)
        {
            CanExecute = static context => context.Selection is [{ Kind: CatalogItemKind.File }]
        },
        new(DescriptionCommandId, GetText(GenDescKeys.GenerateDescription), FileMenuLocation, 20)
        {
            CanExecute = static context => context.Selection is [{ Kind: CatalogItemKind.File }]
        }
    ];

    /// <inheritdoc />
    public async Task ExecuteMenuCommandAsync(string commandId, MenuCommandContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!string.Equals(commandId, NfoCommandId, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(commandId, DescriptionCommandId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var entryId = context.Properties is not null &&
                      context.Properties.TryGetValue("EntryId", out var selectedId) &&
                      !string.IsNullOrWhiteSpace(selectedId)
            ? selectedId
            : null;
        if (entryId is null)
        {
            await NotifyAsync(context, GetText(GenDescKeys.NoSelection), cancellationToken);
            return;
        }

        if (catalogService is null)
        {
            await NotifyAsync(context, GetText(GenDescKeys.HostUnavailable), cancellationToken);
            return;
        }

        CatalogItem? record;
        try
        {
            record = await ReadEntryAsync(entryId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await NotifyAsync(context, FormatText(GenDescKeys.GenerationFailed,
                exception.Message), cancellationToken);
            return;
        }

        if (record is not { Kind: CatalogItemKind.File })
        {
            await NotifyAsync(context, GetText(GenDescKeys.FileUnavailable), cancellationToken);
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
            await NotifyAsync(context, FormatText(GenDescKeys.GenerationFailed,
                GenDescKeys.DescribeException(exception)), cancellationToken);
            return;
        }

        if (kind == TemplateInfo.NfoKind)
        {
            await SaveNfoAsync(context, entry, result, cancellationToken);
        }
        else
        {
            await ShowDescriptionAsync(entry, result);
        }
    }

    /// <summary>Reads the stored properties of one entry from the catalog snapshot.</summary>
    private async Task<CatalogItem?> ReadEntryAsync(string entryId, CancellationToken cancellationToken)
    {
        using var repository = catalogService!.Active;
        return await repository.Items.FindByIdAsync(entryId, cancellationToken).ConfigureAwait(false);

    }

    private async Task SaveNfoAsync(MenuCommandContext context, GenDescEntryContext entry, GenDescResult result,
        CancellationToken cancellationToken)
    {
        var title = GetText(GenDescKeys.SaveNfoTitle) + " - " + entry.FileName;
        var suggestedName = Path.GetFileNameWithoutExtension(entry.FileName) + ".nfo";
        var viewModel = new NfoSaveDialogViewModel(title, suggestedName, result.Text,
            path => NotifyAsync(context, FormatText(GenDescKeys.NfoSaved, path),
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

    private static Task NotifyAsync(MenuCommandContext context, string message, CancellationToken cancellationToken) =>
        context.HostApi?.NotifyAsync(message, cancellationToken) ?? Task.CompletedTask;
}
