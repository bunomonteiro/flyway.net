using System.Text.Json.Serialization;

namespace Flyway.net.Results;

/// <summary>What the results of the Flyway commands have in common.</summary>
public abstract record FlywayResult
{
    /// <summary>Version of the Flyway that answered.</summary>
    public virtual string? FlywayVersion { get; init; }

    /// <summary>Name of the database.</summary>
    public string? Database { get; init; }

    /// <summary>
    /// What Flyway reported while running, in order: its own messages and what migrations and callbacks
    /// wrote, such as the tables of a <c>select</c> and the notices of the database.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<FlywayLogEntry> Log { get; init; } = Array.Empty<FlywayLogEntry>();

    /// <summary>Warnings of the command.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
}
