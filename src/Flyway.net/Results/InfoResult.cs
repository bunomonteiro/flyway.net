using System.Text.Json.Serialization;

namespace Flyway.net.Results;

public sealed record InfoResult : FlywayResult
{
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? SchemaName { get; init; }

    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? SchemaVersion { get; init; }

    public bool AllSchemasEmpty { get; init; }

    public IReadOnlyList<MigrationInfo> Migrations { get; init; } = Array.Empty<MigrationInfo>();
}

/// <summary>One migration as <c>info</c> sees it. What Flyway leaves empty is null here.</summary>
public sealed record MigrationInfo
{
    /// <summary>For example <c>Versioned</c> or <c>Repeatable</c>.</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>Null for repeatable migrations.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Version { get; init; }

    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? RawVersion { get; init; }

    public string Description { get; init; } = string.Empty;

    public string Type { get; init; } = string.Empty;

    /// <summary>For example <c>Pending</c>, <c>Success</c> or <c>Failed</c>.</summary>
    public string State { get; init; } = string.Empty;

    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Filepath { get; init; }

    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? InstalledBy { get; init; }

    /// <summary>Null while the migration is not applied.</summary>
    [JsonPropertyName("installedOnUTC")]
    [JsonConverter(typeof(EmptyAsNullDateConverter))]
    public DateTimeOffset? InstalledOn { get; init; }

    /// <summary>Milliseconds.</summary>
    public long ExecutionTime { get; init; }

    /// <summary><c>Yes</c> or <c>No</c>; null when it does not apply.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Undoable { get; init; }
}
