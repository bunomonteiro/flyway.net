namespace Flyway.net.Results;

public sealed record TestConnectionResult : FlywayResult
{
    public IReadOnlyList<string> SuccessfulConnections { get; init; } = Array.Empty<string>();
}
