using System.Text.Json.Serialization;

namespace Flyway.net.Results;

/// <summary>Result of <c>version</c>.</summary>
public sealed record VersionResult : FlywayResult
{
    // version and list-engines call it "version".
    /// <inheritdoc />
    [JsonPropertyName("version")]
    public override string? FlywayVersion { get; init; }

    /// <summary>Null in the open source edition.</summary>
    public string? Edition { get; init; }

    /// <summary>Plugins of this Flyway.</summary>
    public IReadOnlyList<PluginVersion> PluginVersions { get; init; } = Array.Empty<PluginVersion>();
}

/// <summary>A plugin of Flyway.</summary>
public sealed record PluginVersion
{
    /// <summary>Name of the plugin.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Version of the plugin.</summary>
    public string? Version { get; init; }

    /// <summary>Whether it has a license.</summary>
    public bool IsLicensed { get; init; }
}
