namespace Flyway.net.Results;

/// <summary>Result of <c>testConnection</c>.</summary>
public sealed record TestConnectionResult : FlywayResult
{
    /// <summary>What could be connected to.</summary>
    public IReadOnlyList<string> SuccessfulConnections { get; init; } = Array.Empty<string>();
}
