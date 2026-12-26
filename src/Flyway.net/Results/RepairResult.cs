using System.Text.Json.Serialization;

namespace Flyway.net.Results;

public sealed record RepairResult : FlywayResult
{
    public IReadOnlyList<string> RepairActions { get; init; } = Array.Empty<string>();

    public IReadOnlyList<RepairedMigration> MigrationsAligned { get; init; } = Array.Empty<RepairedMigration>();

    public IReadOnlyList<RepairedMigration> MigrationsDeleted { get; init; } = Array.Empty<RepairedMigration>();

    public IReadOnlyList<RepairedMigration> MigrationsRemoved { get; init; } = Array.Empty<RepairedMigration>();
}

public sealed record RepairedMigration
{
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Version { get; init; }

    public string Description { get; init; } = string.Empty;

    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Filepath { get; init; }
}
