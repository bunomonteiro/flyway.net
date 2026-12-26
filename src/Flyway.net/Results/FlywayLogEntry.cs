namespace Flyway.net.Results;

/// <summary>One line of what Flyway reports while it runs.</summary>
public sealed record FlywayLogEntry
{
    /// <summary><c>INFO</c>, <c>WARN</c>, <c>ERROR</c> and so on.</summary>
    public string Level { get; init; } = string.Empty;

    /// <summary>The text, which may be a row of the table of a <c>select</c>.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>The level and the message.</summary>
    public override string ToString() => $"{Level}: {Message}";
}
