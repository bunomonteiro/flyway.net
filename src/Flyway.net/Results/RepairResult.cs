using System.Text.Json.Serialization;

namespace Flyway.net.Results;

/// <summary>Result of <c>repair</c>.</summary>
public sealed record RepairResult : FlywayResult
{
    /// <summary>What was done.</summary>
    public IReadOnlyList<string> RepairActions { get; init; } = Array.Empty<string>();

    /// <summary>History entries aligned with the available migrations.</summary>
    public IReadOnlyList<RepairedMigration> MigrationsAligned { get; init; } = Array.Empty<RepairedMigration>();

    /// <summary>History entries marked as deleted.</summary>
    public IReadOnlyList<RepairedMigration> MigrationsDeleted { get; init; } = Array.Empty<RepairedMigration>();

    /// <summary>Failed entries removed from the history.</summary>
    public IReadOnlyList<RepairedMigration> MigrationsRemoved { get; init; } = Array.Empty<RepairedMigration>();
}

/// <summary>A history entry changed by <c>repair</c>.</summary>
public sealed record RepairedMigration
{
    /// <summary>Null for repeatable migrations.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Version { get; init; }

    /// <summary>Description of the migration.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Script, as Flyway sees it.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Filepath { get; init; }
}
