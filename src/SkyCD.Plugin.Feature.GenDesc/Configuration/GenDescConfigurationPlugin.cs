using SkyCD.SDK.Services;
using SkyCD.SDK.Collections;
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Automation;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.GenDesc.Localization;
using SkyCD.Plugin.Feature.GenDesc.Models;
using SkyCD.Plugin.Feature.GenDesc.ViewModels;
using SkyCD.Plugin.Feature.GenDesc.Views;
using SkyCD.SDK.Capabilities.Configuration;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Localization;
using SkyCD.UI.Localization;

namespace SkyCD.Plugin.Feature.GenDesc.Configuration;

/// <summary>
/// Contributes the two GenDesc template pages to Options: info files and torrent-site post descriptions.
/// Accepting an Options page saves its templates to the template store.
/// </summary>
public sealed class GenDescConfigurationPlugin(ITranslationService? translationService = null, IPluginDatabaseService? database = null, IUserInterfaceService? userInterface = null) : IPluginConfigurationCapability, IMimeTypeRegistryConsumer
{
    private string GetText(string key) => translationService?.Get(key) ?? GenDescKeys.Text.Get(key);

    private string FormatText(string key, params object[] arguments) =>
        translationService?.Format(key, arguments) ?? GenDescKeys.Text.Format(key, arguments);

    private IMimeTypeRegistry? mimeTypes;

    public void InitializeMimeTypeRegistry(IMimeTypeRegistry registry) => mimeTypes = registry;
    internal const string InfoFilesConfigurationId = "gendesc-info-files";
    internal const string PostDescriptionsConfigurationId = "gendesc-post-descriptions";

    internal const string AutomaticTranslatorSetting = "automaticTranslator";
    internal const string AutomaticTranslatorConfigurationId = "gendesc-automatic-translator";

    public IReadOnlyDictionary<string, IPluginConfigurationPage> ConfigurationPages => new Dictionary<string, IPluginConfigurationPage>
    {
        [InfoFilesConfigurationId] = new OptionsPage(this, InfoFilesConfigurationId, GenDescKeys.InfoFilesTitle, 50, userInterface),
        [PostDescriptionsConfigurationId] = new OptionsPage(this, PostDescriptionsConfigurationId, GenDescKeys.PostDescriptionsTitle, 51, userInterface),
        [AutomaticTranslatorConfigurationId] = new OptionsPage(this, AutomaticTranslatorConfigurationId, "window.options.automatic_translator.title", 52, userInterface)
    };

    internal string? TemplateDirectory { get; set; }

    private sealed class OptionsPage(GenDescConfigurationPlugin plugin, string id, string titleKey, int order,
        IUserInterfaceService? userInterface) : IPluginConfigurationPage
    {
        public string Title => plugin.GetText(titleKey);
        public string Group => plugin.GetText(GenDescKeys.OptionsGroup);
        public int Order => order;
        public Task OpenAsync(CancellationToken cancellationToken = default) =>
            userInterface?.AvailableConfigurationPages.TryGetValue($"plugin:skycd.ai-gendesc/{id}", out var page) == true
                ? page.OpenAsync(cancellationToken) : Task.CompletedTask;
        public async Task<IPluginConfigurationPageInstance> CreatePageAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (id == AutomaticTranslatorConfigurationId) return plugin.CreateTranslationPage();
            var viewModel = await Task.Run(() => plugin.CreateTemplatesViewModel(id), cancellationToken).ConfigureAwait(false);
            return new TemplatesInstance(viewModel!);
        }
    }

    private sealed class TemplatesInstance(GenDescTemplatesViewModel viewModel) : IPluginConfigurationPageInstance
    {
        private GenDescTemplatesView? view;
        public object Content => view ??= new GenDescTemplatesView { DataContext = viewModel };
        public bool IsChanged => viewModel.IsChanged;
        public Task<bool> ValidateAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(viewModel.ValidateDrafts(out _));
        }
        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!viewModel.SaveDrafts()) throw new InvalidOperationException(viewModel.ErrorText);
            return Task.CompletedTask;
        }
    }

    private IPluginConfigurationPageInstance CreateTranslationPage()
    {
        var storage = database?.GetSettingsCollection<GenDescSettings, string>()
            ?? throw new InvalidOperationException("Plugin settings storage is unavailable.");
        var selectedId = storage.Get().AutomaticTranslator;
        var choices = new List<TranslatorChoice> { new(null, GetText("window.options.automatic_translator.default")) };
        choices.AddRange((translationService?.ConfiguredAutomaticTranslators ?? [])
            .Select(service => new TranslatorChoice(service.Id, service.Name)));
        if (selectedId is not null && choices.All(choice => choice.Id != selectedId))
            choices.Add(new TranslatorChoice(selectedId, FormatText("window.options.automatic_translator.unavailable", selectedId)));
        return new TranslationInstance(storage, selectedId, choices, GetText("window.options.automatic_translator.title"));
    }

    private sealed class TranslationInstance(IPluginSettingsCollection<GenDescSettings, string> storage, string? selectedId,
        IReadOnlyList<TranslatorChoice> choices, string label) : IPluginConfigurationPageInstance
    {
        private string? saved = selectedId;
        private GenDescTranslationView? view;
        public object Content
        {
            get
            {
                if (view is not null) return view;
                view = new GenDescTranslationView();
                view.TranslatorLabel.Text = label;
                AutomationProperties.SetName(view.TranslatorPicker, label);
                view.TranslatorPicker.ItemsSource = choices;
                view.TranslatorPicker.SelectedItem = choices.First(choice => choice.Id == saved);
                return view;
            }
        }
        private string? Selection => view is null ? saved : (view.TranslatorPicker.SelectedItem as TranslatorChoice)?.Id;
        public bool IsChanged => saved != Selection;
        public Task<bool> ValidateAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = Selection;
            if (saved != current)
            {
                storage.Save(new GenDescSettings { AutomaticTranslator = current });
                saved = current;
            }
            return Task.CompletedTask;
        }
    }

    private sealed record TranslatorChoice(string? Id, string Name);

    /// <summary>Creates the template editor for the given configuration id, or null for an unknown id.</summary>
    internal GenDescTemplatesViewModel? CreateTemplatesViewModel(string configurationId) =>
        TemplateKind(configurationId) is { } kind
            ? new GenDescTemplatesViewModel(kind, TemplateDirectory, mimeTypes)
            : null;

    private static string? TemplateKind(string configurationId) =>
        configurationId.Equals(InfoFilesConfigurationId, StringComparison.OrdinalIgnoreCase) ? TemplateInfo.NfoKind
        : configurationId.Equals(PostDescriptionsConfigurationId, StringComparison.OrdinalIgnoreCase)
            ? TemplateInfo.DescriptionKind
            : null;
}
