using System.Text.Json.Serialization;

namespace Flyway.net.Results;

public sealed record MigrateResult : FlywayResult
{
    public bool Success { get; init; }

    public string? DatabaseType { get; init; }

    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? SchemaName { get; init; }

    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? InitialSchemaVersion { get; init; }

    /// <summary>Null when nothing was applied.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? TargetSchemaVersion { get; init; }

    public int MigrationsExecuted { get; init; }

    /// <summary>Milliseconds.</summary>
    public long TotalMigrationTime { get; init; }

    public IReadOnlyList<AppliedMigration> Migrations { get; init; } = Array.Empty<AppliedMigration>();
}

public sealed record AppliedMigration
{
    public string Category { get; init; } = string.Empty;

    /// <summary>Null for repeatable migrations.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Version { get; init; }

    public string Description { get; init; } = string.Empty;

    public string Type { get; init; } = string.Empty;

    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Filepath { get; init; }

    /// <summary>Milliseconds.</summary>
    public long ExecutionTime { get; init; }
}
