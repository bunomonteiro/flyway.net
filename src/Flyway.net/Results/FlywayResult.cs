namespace Flyway.net.Results;

/// <summary>What the results of the Flyway commands have in common.</summary>
public abstract record FlywayResult
{
    /// <summary>Version of the Flyway that answered.</summary>
    public virtual string? FlywayVersion { get; init; }

    /// <summary>Name of the database.</summary>
    public string? Database { get; init; }

    /// <summary>Warnings of the command.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
}
