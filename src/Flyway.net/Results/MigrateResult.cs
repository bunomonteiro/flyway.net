using System.Text.Json.Serialization;

namespace Flyway.net.Results;

/// <summary>Result of <c>migrate</c>.</summary>
public sealed record MigrateResult : FlywayResult
{
    /// <summary>Whether the migration succeeded.</summary>
    public bool Success { get; init; }

    /// <summary>For example <c>PostgreSQL</c>.</summary>
    public string? DatabaseType { get; init; }

    /// <summary>Schema, when Flyway reports one.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? SchemaName { get; init; }

    /// <summary>Version before the command; null if there was none.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? InitialSchemaVersion { get; init; }

    /// <summary>Null when nothing was applied.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? TargetSchemaVersion { get; init; }

    /// <summary>How many migrations ran.</summary>
    public int MigrationsExecuted { get; init; }

    /// <summary>Milliseconds.</summary>
    public long TotalMigrationTime { get; init; }

    /// <summary>The migrations that ran.</summary>
    public IReadOnlyList<AppliedMigration> Migrations { get; init; } = Array.Empty<AppliedMigration>();
}

/// <summary>A migration run by <c>migrate</c>.</summary>
public sealed record AppliedMigration
{
    /// <summary>For example <c>Versioned</c> or <c>Repeatable</c>.</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>Null for repeatable migrations.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Version { get; init; }

    /// <summary>Description taken from the file name.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>For example <c>SQL</c>.</summary>
    public string Type { get; init; } = string.Empty;

    /// <summary>Script, as Flyway sees it.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Filepath { get; init; }

    /// <summary>Milliseconds.</summary>
    public long ExecutionTime { get; init; }
}
