using SkyCD.SDK.Database.PluginData;
using SkyCD.SDK.Localization;
using System.Collections.Generic;
using CommandDotNet;
using SkyCD.Plugin.Feature.GenDesc.Configuration;
using System;
using SkyCD.Plugin.Feature.GenDesc.Models;
using SkyCD.Plugin.Feature.GenDesc.Localization;
using SkyCD.SDK.Console;

namespace SkyCD.Plugin.Feature.GenDesc.Cli;

/// <summary>Groups the <c>gendesc</c> commands: <c>gendesc nfo</c> and <c>gendesc description</c>.</summary>
[Command("gendesc",
    Description = GenDescKeys.CatalogNamespace + ".message.cli_help.gen_desc_cli.description")]
public sealed class GenDescCliCommand : IConsolePluginCapability, IDisposable
{
    [Subcommand] public GenDescNfoCommand Nfo { get; } = new();

    [Subcommand] public GenDescDescriptionCommand Description { get; } = new();

    private readonly ITranslationService? translationService;
    private readonly IPluginSettingsCollection<GenDescSettings, string>? storage;

    public GenDescCliCommand(ITranslationService? translationService = null, IPluginDatabaseService? database = null)
    {
        this.translationService = translationService;
        storage = database?.GetSettingsCollection<GenDescSettings, string>();
        OnSettingsChanged(this, storage?.Get() ?? new GenDescSettings());
        if (storage is not null) storage.Changed += OnSettingsChanged;
    }

    private void OnSettingsChanged(object? sender, GenDescSettings settings)
    {
        var operations = new GenDescCliOperations(translationService, settings.AutomaticTranslator);
        Nfo.SetOperations(operations);
        Description.SetOperations(operations);
    }

    public void Dispose()
    {
        if (storage is not null) storage.Changed -= OnSettingsChanged;
    }
}
