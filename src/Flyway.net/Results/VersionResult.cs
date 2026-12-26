using System.Text.Json.Serialization;

namespace Flyway.net.Results;

public sealed record VersionResult : FlywayResult
{
    // version and list-engines call it "version".
    [JsonPropertyName("version")]
    public override string? FlywayVersion { get; init; }

    /// <summary>Null in the open source edition.</summary>
    public string? Edition { get; init; }

    public IReadOnlyList<PluginVersion> PluginVersions { get; init; } = Array.Empty<PluginVersion>();
}

public sealed record PluginVersion
{
    public string Name { get; init; } = string.Empty;

    public string? Version { get; init; }

    public bool IsLicensed { get; init; }
}
