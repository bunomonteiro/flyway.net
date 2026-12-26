using System.Text.Json.Serialization;

namespace Flyway.net.Results;

/// <summary>Result of <c>list-engines</c>.</summary>
public sealed record ListEnginesResult : FlywayResult
{
    /// <inheritdoc />
    [JsonPropertyName("version")]
    public override string? FlywayVersion { get; init; }

    /// <summary>Edition of Flyway, when it says.</summary>
    public string? Edition { get; init; }

    /// <summary>Supported databases.</summary>
    [JsonPropertyName("dbInfoResults")]
    public IReadOnlyList<DatabaseEngine> Engines { get; init; } = Array.Empty<DatabaseEngine>();
}

/// <summary>A database Flyway supports.</summary>
public sealed record DatabaseEngine
{
    /// <summary>Name of the database.</summary>
    public string Name { get; init; } = string.Empty;
}
