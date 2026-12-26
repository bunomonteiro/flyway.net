using System.Globalization;

namespace Flyway.net;

/// <summary>
/// Parameters of a Flyway command. What is left null is not sent, so that the configuration files and the
/// <c>FLYWAY_*</c> environment variables apply. What is set here takes precedence over them.
/// Paths and URLs are read where Flyway runs: with Docker, inside the container.
/// </summary>
/// <remarks>
/// Everything but <see cref="Password"/> goes on the command line, where other processes can see it.
/// </remarks>
public sealed record FlywaySettings
{
    public string? Url { get; init; }

    public string? Driver { get; init; }

    public string? User { get; init; }

    /// <summary>Sent in the <c>FLYWAY_PASSWORD</c> environment variable, not on the command line.</summary>
    public string? Password { get; init; }

    public int? ConnectRetries { get; init; }

    /// <summary>Flyway deprecated it in 12.5 in favour of an <c>afterConnect</c> callback.</summary>
    public string? InitSql { get; init; }

    public IReadOnlyList<string>? Schemas { get; init; }

    public string? Table { get; init; }

    public bool? CreateSchemas { get; init; }

    /// <summary>For example <c>filesystem:sql</c>.</summary>
    public IReadOnlyList<string>? Locations { get; init; }

    public bool? FailOnMissingLocations { get; init; }

    public IReadOnlyList<string>? JarDirs { get; init; }

    public IReadOnlyList<string>? Resolvers { get; init; }

    public bool? SkipDefaultResolvers { get; init; }

    public IReadOnlyList<string>? Callbacks { get; init; }

    public bool? SkipDefaultCallbacks { get; init; }

    public string? SqlMigrationPrefix { get; init; }

    public string? RepeatableSqlMigrationPrefix { get; init; }

    public string? SqlMigrationSeparator { get; init; }

    public IReadOnlyList<string>? SqlMigrationSuffixes { get; init; }

    public string? Encoding { get; init; }

    public bool? ValidateMigrationNaming { get; init; }

    public bool? PlaceholderReplacement { get; init; }

    public IReadOnlyDictionary<string, string>? Placeholders { get; init; }

    public string? PlaceholderPrefix { get; init; }

    public string? PlaceholderSuffix { get; init; }

    public string? ScriptPlaceholderPrefix { get; init; }

    public string? ScriptPlaceholderSuffix { get; init; }

    /// <summary>
    /// Properties of the JDBC driver. Flyway only takes them for the environment in use, so
    /// <see cref="Environment"/> is required with them; <c>default</c> will do without configuration files.
    /// </summary>
    public IReadOnlyDictionary<string, string>? JdbcProperties { get; init; }

    public bool? Group { get; init; }

    public bool? Mixed { get; init; }

    public bool? ExecuteInTransaction { get; init; }

    public int? LockRetryCount { get; init; }

    public string? InstalledBy { get; init; }

    /// <summary>A version such as <c>1.2</c>, or <c>latest</c>, <c>current</c> or <c>next</c>.</summary>
    public string? Target { get; init; }

    public bool? OutOfOrder { get; init; }

    public bool? SkipExecutingMigrations { get; init; }

    public bool? ValidateOnMigrate { get; init; }

    /// <summary>Patterns of <c>type:state</c>, such as <c>*:pending</c>.</summary>
    public IReadOnlyList<string>? IgnoreMigrationPatterns { get; init; }

    /// <summary>Flyway disables <c>clean</c> unless this is false.</summary>
    public bool? CleanDisabled { get; init; }

    public string? BaselineVersion { get; init; }

    public string? BaselineDescription { get; init; }

    public bool? BaselineOnMigrate { get; init; }

    /// <summary>Environment of the configuration files to use.</summary>
    public string? Environment { get; init; }

    public IReadOnlyList<string>? ConfigFiles { get; init; }

    public string? ConfigFileEncoding { get; init; }

    /// <summary>Also writes the output of Flyway to this file.</summary>
    public string? OutputFile { get; init; }

    /// <summary>
    /// Parameters without a property here, such as those of the paid editions: the name, without the
    /// leading dash, and the value. A parameter already set by a property cannot be repeated.
    /// </summary>
    public IReadOnlyDictionary<string, string>? AdditionalParameters { get; init; }

    // The generated one would print the password.
    public override string ToString() => nameof(FlywaySettings);

    internal IReadOnlyList<string> ToArguments()
    {
        var parameters = new List<KeyValuePair<string, string>>();

        void Add(string name, string? value)
        {
            if (value is not null)
            {
                parameters.Add(new KeyValuePair<string, string>(name, value));
            }
        }

        void AddFlag(string name, bool? value) => Add(name, value is null ? null : value.Value ? "true" : "false");

        void AddNumber(string name, int? value) => Add(name, value?.ToString(CultureInfo.InvariantCulture));

        void AddList(string name, IReadOnlyList<string>? values)
        {
            if (values is null || values.Count == 0)
            {
                return;
            }

            if (values.Any(value => value.IndexOf(',') >= 0))
            {
                throw new ArgumentException($"A value of '{name}' has a comma, which Flyway reads as a separator.");
            }

            Add(name, string.Join(",", values));
        }

        void AddMap(string name, IReadOnlyDictionary<string, string>? values)
        {
            foreach (var pair in values ?? new Dictionary<string, string>())
            {
                Add($"{name}.{pair.Key}", pair.Value);
            }
        }

        Add("url", Url);
        Add("driver", Driver);
        Add("user", User);
        AddNumber("connectRetries", ConnectRetries);
        Add("initSql", InitSql);
        AddList("schemas", Schemas);
        Add("table", Table);
        AddFlag("createSchemas", CreateSchemas);
        AddList("locations", Locations);
        AddFlag("failOnMissingLocations", FailOnMissingLocations);
        AddList("jarDirs", JarDirs);
        AddList("resolvers", Resolvers);
        AddFlag("skipDefaultResolvers", SkipDefaultResolvers);
        AddList("callbacks", Callbacks);
        AddFlag("skipDefaultCallbacks", SkipDefaultCallbacks);
        Add("sqlMigrationPrefix", SqlMigrationPrefix);
        Add("repeatableSqlMigrationPrefix", RepeatableSqlMigrationPrefix);
        Add("sqlMigrationSeparator", SqlMigrationSeparator);
        AddList("sqlMigrationSuffixes", SqlMigrationSuffixes);
        Add("encoding", Encoding);
        AddFlag("validateMigrationNaming", ValidateMigrationNaming);
        AddFlag("placeholderReplacement", PlaceholderReplacement);
        AddMap("placeholders", Placeholders);
        Add("placeholderPrefix", PlaceholderPrefix);
        Add("placeholderSuffix", PlaceholderSuffix);
        Add("scriptPlaceholderPrefix", ScriptPlaceholderPrefix);
        Add("scriptPlaceholderSuffix", ScriptPlaceholderSuffix);

        if (JdbcProperties is { Count: > 0 })
        {
            // For any other environment Flyway would ignore them without a word.
            if (string.IsNullOrWhiteSpace(Environment))
            {
                throw new ArgumentException($"{nameof(JdbcProperties)} requires {nameof(Environment)} to be set.");
            }

            AddMap($"environments.{Environment}.jdbcProperties", JdbcProperties);
        }

        AddFlag("group", Group);
        AddFlag("mixed", Mixed);
        AddFlag("executeInTransaction", ExecuteInTransaction);
        AddNumber("lockRetryCount", LockRetryCount);
        Add("installedBy", InstalledBy);
        Add("target", Target);
        AddFlag("outOfOrder", OutOfOrder);
        AddFlag("skipExecutingMigrations", SkipExecutingMigrations);
        AddFlag("validateOnMigrate", ValidateOnMigrate);
        AddList("ignoreMigrationPatterns", IgnoreMigrationPatterns);
        AddFlag("cleanDisabled", CleanDisabled);
        Add("baselineVersion", BaselineVersion);
        Add("baselineDescription", BaselineDescription);
        AddFlag("baselineOnMigrate", BaselineOnMigrate);
        Add("environment", Environment);
        AddList("configFiles", ConfigFiles);
        Add("configFileEncoding", ConfigFileEncoding);
        Add("outputFile", OutputFile);

        var names = new HashSet<string>(parameters.Select(parameter => parameter.Key), StringComparer.OrdinalIgnoreCase);

        foreach (var pair in AdditionalParameters ?? new Dictionary<string, string>())
        {
            if (pair.Key.Length == 0 || pair.Key[0] == '-' || pair.Key.IndexOf('=') >= 0)
            {
                throw new ArgumentException($"'{pair.Key}' is not a parameter name: give it without '-' and '='.");
            }

            if (!names.Add(pair.Key))
            {
                throw new ArgumentException($"'{pair.Key}' is set twice, which makes Flyway fail.");
            }

            Add(pair.Key, pair.Value);
        }

        return parameters.Select(parameter => $"-{parameter.Key}={parameter.Value}").ToList();
    }
}
