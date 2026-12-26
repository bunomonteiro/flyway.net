using System.Text.Json.Serialization;

namespace Flyway.net.Results;

public sealed record ListEnginesResult : FlywayResult
{
    [JsonPropertyName("version")]
    public override string? FlywayVersion { get; init; }

    public string? Edition { get; init; }

    [JsonPropertyName("dbInfoResults")]
    public IReadOnlyList<DatabaseEngine> Engines { get; init; } = Array.Empty<DatabaseEngine>();
}

public sealed record DatabaseEngine
{
    public string Name { get; init; } = string.Empty;
}
