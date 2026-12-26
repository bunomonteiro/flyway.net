namespace Flyway.net.Configuration;

/// <summary>
/// An <c>[environments.name]</c> section: how to connect. Flyway only accepts these keys there.
/// </summary>
public sealed record FlywayEnvironment
{
    /// <summary>JDBC URL of the database.</summary>
    public string? Url { get; init; }

    /// <summary>User of the database.</summary>
    public string? User { get; init; }

    /// <summary>
    /// Saved as plain text. Flyway replaces <c>${env.NAME}</c> with an environment variable,
    /// which keeps the password out of the file.
    /// </summary>
    public string? Password { get; init; }

    /// <summary>Class of the JDBC driver, when the URL is not enough to tell.</summary>
    public string? Driver { get; init; }

    /// <summary>Schemas managed by Flyway.</summary>
    public IReadOnlyList<string>? Schemas { get; init; }

    /// <summary>How many times to retry connecting.</summary>
    public int? ConnectRetries { get; init; }

    /// <summary>The longest wait between those retries, in seconds.</summary>
    public int? ConnectRetriesInterval { get; init; }

    /// <summary>SQL run on each new connection.</summary>
    public string? InitSql { get; init; }

    /// <summary>Properties of the JDBC driver.</summary>
    public IReadOnlyDictionary<string, string>? JdbcProperties { get; init; }

    // The generated one would print the password.
    /// <inheritdoc cref="FlywaySettings.ToString" />
    public override string ToString() => nameof(FlywayEnvironment);
}
