using SkyCD.TestSupport;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Feature.GenDesc.Localization;
using SkyCD.Plugin.Feature.GenDesc.Views;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.Menu;
using Avalonia.Controls;
using SkyCD.SDK.Services;
using SkyCD.UI.Localization;

namespace SkyCD.Plugin.Feature.GenDesc.Tests;

/// <summary>Registers the plugin catalogs so notification assertions see real messages.</summary>
internal static class GenDescTestLocalization
{
    private static readonly object Gate = new();
    private static bool registered;

    public static void EnsureRegistered()
    {
        lock (Gate)
        {
            if (registered) return;
            // The host moved TranslationCatalogRegistration into internal SkyCD.Core code
            // (SkyCD#3060), so the plugin test suite joins embedded catalogs the same way inline.
            var catalogs = TestTranslationRegistry.Collect(registry => new GenDescPlugin(registry: registry));
            LocalizationService.Current.Register(GenDescKeys.Namespace, culture =>
            {
                var documents = catalogs.Select(catalog => catalog.GetCatalog(culture)).OfType<string>().ToArray();
                return documents.Length == 0 ? null : string.Join("\n", documents);
            });
            registered = true;
        }
    }

}

internal sealed class RecordingHostCommandApi : IHostCommandApi
{
    public List<string> Messages { get; } = [];

    public Task NavigateToNodeAsync(long nodeId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task NotifyAsync(string message, CancellationToken cancellationToken = default)
    {
        Messages.Add(message);
        return Task.CompletedTask;
    }
}

/// <summary>Serves one catalog snapshot so the plugin resolves the selected entry's stored properties.</summary>
internal sealed class FakeCatalogService : ICatalogCollection, ICatalog, ICatalogItemsCollection
{
    public string Id => "test";
    public ICatalog Active => this;
    public ICatalog CreateTemporary() => throw new NotSupportedException();
    public ICatalogItemsCollection Items => this;
    public SkyCD.SDK.Properties.PropertiesCollection Properties { get; } = new();
    public Task SaveAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    event EventHandler<ICatalog>? IQueryableCollection<ICatalog, string>.Changed { add { } remove { } }
    event EventHandler<CatalogItem>? IQueryableCollection<CatalogItem, string>.Changed { add { } remove { } }
    ICatalog? IQueryableCollection<ICatalog, string>.FindById(string id) => id == Id ? this : null;
    Type IQueryable.ElementType => typeof(CatalogItem);
    System.Linq.Expressions.Expression IQueryable.Expression => QueryDocuments().Expression;
    IQueryProvider IQueryable.Provider => QueryDocuments().Provider;
    IEnumerator<ICatalog> IEnumerable<ICatalog>.GetEnumerator() => ((IEnumerable<ICatalog>)new ICatalog[] { this }).GetEnumerator();
    IEnumerator<CatalogItem> IEnumerable<CatalogItem>.GetEnumerator() => QueryDocuments().GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => QueryDocuments().GetEnumerator();
    public void Dispose() { }
    public Task<CatalogItem?> GetDocumentAsync(string id, CancellationToken cancellationToken = default)
        => Task.FromResult(records.SingleOrDefault(record => record.Id == id));

    private readonly IReadOnlyList<CatalogItem> records;

    public FakeCatalogService(params CatalogItem[] records) => this.records = records;

    public string? OpenedCatalogPath => null;

    public IQueryable<CatalogItem> QueryDocuments() => records.AsQueryable();

    public Task ReplaceAsync(IAsyncEnumerable<CatalogItem> documents,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task UpsertAsync(ICatalogMediaToken token, CatalogItem record,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task DeleteAsync(ICatalogMediaToken token, string sourceRecordId,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

internal sealed class RecordingFilePicker : IGenDescFilePicker
{
    public List<(string Title, GenDescFileType FileType)> OpenRequests { get; } = [];

    public List<(string Title, string SuggestedFileName, GenDescFileType FileType)> SaveRequests { get; } = [];

    public string? OpenResult { get; set; }

    public string? SaveResult { get; set; }

    public Task<string?> PickOpenAsync(string title, GenDescFileType fileType)
    {
        OpenRequests.Add((title, fileType));
        return Task.FromResult(OpenResult);
    }

    public Task<string?> PickSaveAsync(string title, string suggestedFileName, GenDescFileType fileType)
    {
        SaveRequests.Add((title, suggestedFileName, fileType));
        return Task.FromResult(SaveResult);
    }
}

internal sealed class RecordingDialogApi
{
    public List<(string Title, double Width, double Height)> Requests { get; } = [];

    public Task ShowAsync(string title, double width, double height, Func<Action, Control> createContent)
    {
        Requests.Add((title, width, height));
        return Task.CompletedTask;
    }
}

internal static class GenDescTestData
{
    public const string MovieEntryId = "entry-1";

    /// <summary>A catalog file entry carrying the properties a scan and the user would store.</summary>
    public static CatalogItem Movie(string fileName = "Example.Movie.2024.1080p.mkv",
        string entryId = MovieEntryId)
    {
        var properties = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Title"] = "Example Movie",
            ["Year"] = "2024",
            ["Genre"] = "Action|Drama",
            ["Cast"] = "Actor One|Actor Two",
            ["Plot"] = "A short plot.",
            ["FullName"] = @"C:\media\" + fileName,
            ["LastWriteTime"] = "2024-06-01T12:00:00.0000000Z",
            ["mimetype"] = "video/x-matroska",
            ["ContentType"] = "video/x-matroska"
        };
        return new CatalogItem(entryId, fileName, CatalogItemKind.File)
        {
            Size = 9_126_805_504,
            Properties = new SkyCD.SDK.Properties.PropertiesCollection(properties)
        };
    }
}
