namespace Flyway.net.Results;

/// <summary>What the results of the Flyway commands have in common.</summary>
public abstract record FlywayResult
{
    public virtual string? FlywayVersion { get; init; }

    public string? Database { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
}
