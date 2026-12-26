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
    /// <summary>JDBC URL of the database.</summary>
    public string? Url { get; init; }

    /// <summary>Class of the JDBC driver, when the URL is not enough to tell.</summary>
    public string? Driver { get; init; }

    /// <summary>User of the database.</summary>
    public string? User { get; init; }

    /// <summary>Sent in the <c>FLYWAY_PASSWORD</c> environment variable, not on the command line.</summary>
    public string? Password { get; init; }

    /// <summary>How many times to retry connecting.</summary>
    public int? ConnectRetries { get; init; }

    /// <summary>Flyway deprecated it in 12.5 in favour of an <c>afterConnect</c> callback.</summary>
    public string? InitSql { get; init; }

    /// <summary>Schemas managed by Flyway. The first one holds the schema history table by default.</summary>
    public IReadOnlyList<string>? Schemas { get; init; }

    /// <summary>Schema of the schema history table, and the one migrations start in.</summary>
    public string? DefaultSchema { get; init; }

    /// <summary>Name of the schema history table.</summary>
    public string? Table { get; init; }

    /// <summary>Whether Flyway creates the schemas that do not exist.</summary>
    public bool? CreateSchemas { get; init; }

    /// <summary>For example <c>filesystem:sql</c>.</summary>
    public IReadOnlyList<string>? Locations { get; init; }

    /// <summary>Whether a location that does not exist is an error.</summary>
    public bool? FailOnMissingLocations { get; init; }

    /// <summary>Folders with JDBC drivers and Java migrations.</summary>
    public IReadOnlyList<string>? JarDirs { get; init; }

    /// <summary>Custom migration resolver classes.</summary>
    public IReadOnlyList<string>? Resolvers { get; init; }

    /// <summary>Whether to use only <see cref="Resolvers"/>.</summary>
    public bool? SkipDefaultResolvers { get; init; }

    /// <summary>Callback classes, or locations to scan for them.</summary>
    public IReadOnlyList<string>? Callbacks { get; init; }

    /// <summary>Where to look for SQL callbacks, such as <c>filesystem:callbacks</c>.</summary>
    public IReadOnlyList<string>? CallbackLocations { get; init; }

    /// <summary>Whether to use only <see cref="Callbacks"/>.</summary>
    public bool? SkipDefaultCallbacks { get; init; }

    /// <summary>File name prefix of versioned migrations.</summary>
    public string? SqlMigrationPrefix { get; init; }

    /// <summary>File name prefix of repeatable migrations.</summary>
    public string? RepeatableSqlMigrationPrefix { get; init; }

    /// <summary>Separator between version and description in a file name.</summary>
    public string? SqlMigrationSeparator { get; init; }

    /// <summary>File name suffixes of SQL migrations.</summary>
    public IReadOnlyList<string>? SqlMigrationSuffixes { get; init; }

    /// <summary>Encoding of the SQL migrations.</summary>
    public string? Encoding { get; init; }

    /// <summary>Whether a badly named migration is an error.</summary>
    public bool? ValidateMigrationNaming { get; init; }

    /// <summary>Whether placeholders are replaced in migrations.</summary>
    public bool? PlaceholderReplacement { get; init; }

    /// <summary>Values of the placeholders, by name.</summary>
    public IReadOnlyDictionary<string, string>? Placeholders { get; init; }

    /// <summary>What comes before a placeholder name.</summary>
    public string? PlaceholderPrefix { get; init; }

    /// <summary>What comes after a placeholder name.</summary>
    public string? PlaceholderSuffix { get; init; }

    /// <summary>What comes before the name of a script placeholder.</summary>
    public string? ScriptPlaceholderPrefix { get; init; }

    /// <summary>What comes after the name of a script placeholder.</summary>
    public string? ScriptPlaceholderSuffix { get; init; }

    /// <summary>
    /// Properties of the JDBC driver. Flyway only takes them for the environment in use, so
    /// <see cref="Environment"/> is required with them; <c>default</c> will do without configuration files.
    /// </summary>
    public IReadOnlyDictionary<string, string>? JdbcProperties { get; init; }

    /// <summary>Whether all pending migrations run in one transaction.</summary>
    public bool? Group { get; init; }

    /// <summary>Whether a migration may mix transactional and non-transactional statements.</summary>
    public bool? Mixed { get; init; }

    /// <summary>Whether migrations run within a transaction.</summary>
    public bool? ExecuteInTransaction { get; init; }

    /// <summary>How many times to retry getting the lock.</summary>
    public int? LockRetryCount { get; init; }

    /// <summary>User recorded in the schema history table.</summary>
    public string? InstalledBy { get; init; }

    /// <summary>A version such as <c>1.2</c>, or <c>latest</c>, <c>current</c> or <c>next</c>.</summary>
    public string? Target { get; init; }

    /// <summary>Whether a migration older than the latest applied one still runs.</summary>
    public bool? OutOfOrder { get; init; }

    /// <summary>Records the migrations as applied without running them.</summary>
    public bool? SkipExecutingMigrations { get; init; }

    /// <summary>Whether <c>migrate</c> validates first.</summary>
    public bool? ValidateOnMigrate { get; init; }

    /// <summary>
    /// Patterns of <c>type:state</c>, such as <c>*:pending</c>. An empty list ignores nothing, replacing what
    /// a configuration file says. The other empty lists are not sent.
    /// </summary>
    public IReadOnlyList<string>? IgnoreMigrationPatterns { get; init; }

    /// <summary>Flyway disables <c>clean</c> unless this is false.</summary>
    public bool? CleanDisabled { get; init; }

    /// <summary>Version recorded by <c>baseline</c>.</summary>
    public string? BaselineVersion { get; init; }

    /// <summary>Description recorded by <c>baseline</c>.</summary>
    public string? BaselineDescription { get; init; }

    /// <summary>Whether <c>migrate</c> baselines a schema that is not empty and has no history.</summary>
    public bool? BaselineOnMigrate { get; init; }

    /// <summary>Environment of the configuration files to use.</summary>
    public string? Environment { get; init; }

    /// <summary>Configuration files to read.</summary>
    public IReadOnlyList<string>? ConfigFiles { get; init; }

    /// <summary>Encoding of the configuration files.</summary>
    public string? ConfigFileEncoding { get; init; }

    /// <summary>Also writes the output of Flyway to this file.</summary>
    public string? OutputFile { get; init; }

    /// <summary>
    /// Makes Flyway add its debug messages to <see cref="Results.FlywayResult.Log"/>, to find out what it is
    /// doing. They are many, and can show paths and SQL: mind where you write them.
    /// </summary>
    public bool? Debug { get; init; }

    /// <summary>
    /// Parameters without a property here, such as those of the paid editions: the name, without the
    /// leading dash, and the value. A parameter already set by a property cannot be repeated.
    /// </summary>
    public IReadOnlyDictionary<string, string>? AdditionalParameters { get; init; }

    // The generated one would print the password.
    /// <summary>The name of the type only, so that the password is never printed.</summary>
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
                // Flyway splits the argument at the first one, so the rest of the name would become the value.
                if (pair.Key.IndexOf('=') >= 0)
                {
                    throw new ArgumentException($"A name of '{name}' has '=', which the command line cannot carry.");
                }

                Add($"{name}.{pair.Key}", pair.Value);
            }
        }

        Add("url", Url);
        Add("driver", Driver);
        Add("user", User);
        AddNumber("connectRetries", ConnectRetries);
        Add("initSql", InitSql);
        AddList("schemas", Schemas);
        Add("defaultSchema", DefaultSchema);
        Add("table", Table);
        AddFlag("createSchemas", CreateSchemas);
        AddList("locations", Locations);
        AddFlag("failOnMissingLocations", FailOnMissingLocations);
        AddList("jarDirs", JarDirs);
        // "resolvers" means something else: the property resolvers of an environment.
        AddList("migrationResolvers", Resolvers);
        AddFlag("skipDefaultResolvers", SkipDefaultResolvers);
        AddList("callbacks", Callbacks);
        AddList("callbackLocations", CallbackLocations);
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
        // Sent even when empty, to replace those of a file, or the *:future that Flyway starts with. Flyway
        // does not take an empty value for the other lists.
        if (IgnoreMigrationPatterns is { Count: 0 })
        {
            Add("ignoreMigrationPatterns", string.Empty);
        }
        else
        {
            AddList("ignoreMigrationPatterns", IgnoreMigrationPatterns);
        }
        AddFlag("cleanDisabled", CleanDisabled);
        Add("baselineVersion", BaselineVersion);
        Add("baselineDescription", BaselineDescription);
        AddFlag("baselineOnMigrate", BaselineOnMigrate);
        Add("environment", Environment);
        AddList("configFiles", ConfigFiles);
        Add("configFileEncoding", ConfigFileEncoding);
        Add("outputFile", OutputFile);

        var names = new HashSet<string>(parameters.Select(parameter => parameter.Key), StringComparer.OrdinalIgnoreCase);

        var additional = AdditionalParameters ?? new Dictionary<string, string>();
        ValidateNames(additional.Keys, names);

        foreach (var pair in additional)
        {
            Add(pair.Key, pair.Value);
        }

        var arguments = parameters.Select(parameter => $"-{parameter.Key}={parameter.Value}").ToList();

        if (Debug == true)
        {
            // A flag: Flyway refuses -X=true.
            arguments.Add("-X");
        }

        return arguments;
    }

    /// <summary>Rejects malformed and repeated names of <see cref="AdditionalParameters"/>.</summary>
    /// <param name="names">The names to check.</param>
    /// <param name="used">Names already set, to which the checked ones are added.</param>
    internal static void ValidateNames(IEnumerable<string> names, ISet<string> used)
    {
        foreach (var name in names)
        {
            if (name.Length == 0 || name[0] == '-' || name.IndexOf('=') >= 0)
            {
                throw new ArgumentException($"'{name}' is not a parameter name: give it without '-' and '='.");
            }

            if (!used.Add(name))
            {
                throw new ArgumentException($"'{name}' is set twice, which makes Flyway fail.");
            }
        }
    }
}
