namespace Flyway.net.Results;

public sealed record CleanResult : FlywayResult
{
    public IReadOnlyList<string> SchemasCleaned { get; init; } = Array.Empty<string>();

    public IReadOnlyList<string> SchemasDropped { get; init; } = Array.Empty<string>();
}
