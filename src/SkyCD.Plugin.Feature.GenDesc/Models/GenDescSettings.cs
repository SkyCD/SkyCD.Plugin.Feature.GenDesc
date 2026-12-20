using SkyCD.SDK.Models;

namespace SkyCD.Plugin.Feature.GenDesc.Models;

internal sealed record GenDescSettings : IModel<string>
{
    public string Id => "settings";
    public string? AutomaticTranslator { get; init; }
}
