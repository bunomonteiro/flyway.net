namespace Flyway.net.Configuration;

/// <summary>
/// An <c>[environments.name]</c> section: how to connect. Flyway only accepts these keys there.
/// </summary>
public sealed record FlywayEnvironment
{
    public string? Url { get; init; }

    public string? User { get; init; }

    /// <summary>
    /// Saved as plain text. Flyway replaces <c>${env.NAME}</c> with an environment variable,
    /// which keeps the password out of the file.
    /// </summary>
    public string? Password { get; init; }

    public string? Driver { get; init; }

    public IReadOnlyList<string>? Schemas { get; init; }

    public int? ConnectRetries { get; init; }

    public string? InitSql { get; init; }

    public IReadOnlyList<string>? JarDirs { get; init; }

    public IReadOnlyDictionary<string, string>? JdbcProperties { get; init; }

    // The generated one would print the password.
    public override string ToString() => nameof(FlywayEnvironment);
}
