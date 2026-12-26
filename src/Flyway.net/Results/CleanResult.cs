namespace Flyway.net.Results;

/// <summary>Result of <c>clean</c>.</summary>
public sealed record CleanResult : FlywayResult
{
    /// <summary>Schemas emptied.</summary>
    public IReadOnlyList<string> SchemasCleaned { get; init; } = Array.Empty<string>();

    /// <summary>Schemas removed.</summary>
    public IReadOnlyList<string> SchemasDropped { get; init; } = Array.Empty<string>();
}
