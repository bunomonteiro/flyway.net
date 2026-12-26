using System.Text;
using Tomlyn;
using Tomlyn.Model;

namespace Flyway.net.Configuration;

/// <summary>
/// A <c>flyway.toml</c> file. To use one, pass its path in <see cref="FlywaySettings.ConfigFiles"/>:
/// Flyway reads it, and whatever the settings of a command set takes precedence over it.
/// </summary>
/// <remarks>
/// Keys and sections this class does not know are kept when saving. Comments and formatting are not.
/// Relative paths in the file are resolved by Flyway against its working directory, not the file's.
/// The <c>conf/flyway.toml</c> of an installation is always read as well.
/// </remarks>
public sealed class FlywayConfiguration
{
    private const string FlywaySection = "flyway";
    private const string EnvironmentsSection = "environments";

    private readonly TomlTable _document;

    /// <summary>Creates an empty configuration.</summary>
    public FlywayConfiguration()
        : this(new TomlTable())
    {
    }

    private FlywayConfiguration(TomlTable document) => _document = document;

    /// <summary>
    /// The <c>[flyway]</c> section. How to connect does not go here but in <see cref="Environments"/>;
    /// <see cref="FlywaySettings.Environment"/> says which one is used.
    /// <see cref="FlywaySettings.AdditionalParameters"/> are written but not read back into the property.
    /// </summary>
    public FlywaySettings Settings { get; set; } = new();

    /// <summary>The <c>[environments.*]</c> sections, by name.</summary>
    public IDictionary<string, FlywayEnvironment> Environments { get; } =
        new Dictionary<string, FlywayEnvironment>(StringComparer.Ordinal);

    /// <summary>Reads a file.</summary>
    /// <exception cref="FormatException">The file is not valid; see <see cref="Parse"/>.</exception>
    public static FlywayConfiguration Load(string path) => Parse(File.ReadAllText(path));

    /// <exception cref="FormatException">The text is not TOML, or a known key has a value of the wrong kind.</exception>
    public static FlywayConfiguration Parse(string toml)
    {
        if (toml is null)
        {
            throw new ArgumentNullException(nameof(toml));
        }

        TomlTable document;

        try
        {
            document = TomlSerializer.Deserialize<TomlTable>(toml) ?? new TomlTable();
        }
        catch (TomlException exception)
        {
            throw new FormatException($"Invalid TOML: {exception.Message}", exception);
        }

        var configuration = new FlywayConfiguration(document);
        var flyway = TomlSection.Find(document, FlywaySection);

        if (flyway is not null)
        {
            configuration.Settings = ReadSettings(flyway);
        }

        foreach (var pair in TomlSection.Find(document, EnvironmentsSection)?.Sections() ?? Array.Empty<KeyValuePair<string, TomlSection>>())
        {
            configuration.Environments.Add(pair.Key, ReadEnvironment(pair.Value));
        }

        return configuration;
    }

    /// <summary>Writes the configuration to a file, replacing it.</summary>
    /// <exception cref="ArgumentException">As in <see cref="ToToml"/>.</exception>
    public void Save(string path) => File.WriteAllText(path, ToToml(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    /// <exception cref="ArgumentException"><see cref="Settings"/> has something that does not belong to <c>[flyway]</c>.</exception>
    public string ToToml()
    {
        Validate(Settings);
        WriteSettings(TomlSection.GetOrAdd(_document, FlywaySection), Settings);
        TomlSection.RemoveIfEmpty(_document, FlywaySection);
        WriteEnvironments();

        return TomlSerializer.Serialize(_document);
    }

    private void WriteEnvironments()
    {
        var environments = TomlSection.GetOrAdd(_document, EnvironmentsSection);

        foreach (var removed in environments.Sections().Select(pair => pair.Key).Where(name => !Environments.ContainsKey(name)).ToList())
        {
            environments.Remove(removed);
        }

        foreach (var pair in Environments)
        {
            WriteEnvironment(environments.Section(pair.Key), pair.Value);
        }

        TomlSection.RemoveIfEmpty(_document, EnvironmentsSection);
    }

    // Flyway rejects these in [flyway]; saying so here beats a file that fails when used.
    private static void Validate(FlywaySettings settings)
    {
        var misplaced = new (string Name, object? Value)[]
        {
            (nameof(settings.Url), settings.Url),
            (nameof(settings.User), settings.User),
            (nameof(settings.Password), settings.Password),
            (nameof(settings.Driver), settings.Driver),
            (nameof(settings.Schemas), settings.Schemas),
            (nameof(settings.ConnectRetries), settings.ConnectRetries),
            (nameof(settings.InitSql), settings.InitSql),
            (nameof(settings.JdbcProperties), settings.JdbcProperties),
            (nameof(settings.ConfigFiles), settings.ConfigFiles),
            (nameof(settings.ConfigFileEncoding), settings.ConfigFileEncoding),
            (nameof(settings.OutputFile), settings.OutputFile),
            (nameof(settings.Debug), settings.Debug),
        }
        .Where(property => property.Value is not null)
        .Select(property => property.Name)
        .ToList();

        if (misplaced.Count > 0)
        {
            throw new ArgumentException(
                $"Not allowed in [flyway]: {string.Join(", ", misplaced)}. " +
                $"How to connect goes in {nameof(Environments)}; configuration files, output and debug are chosen when running a command.");
        }
    }

    private static FlywaySettings ReadSettings(TomlSection section) => new()
    {
        Environment = section.String("environment"),
        DefaultSchema = section.String("defaultSchema"),
        Table = section.String("table"),
        CreateSchemas = section.Flag("createSchemas"),
        Locations = section.List("locations"),
        FailOnMissingLocations = section.Flag("failOnMissingLocations"),
        JarDirs = section.List("jarDirs"),
        Resolvers = section.List("resolvers"),
        SkipDefaultResolvers = section.Flag("skipDefaultResolvers"),
        Callbacks = section.List("callbacks"),
        CallbackLocations = section.List("callbackLocations"),
        SkipDefaultCallbacks = section.Flag("skipDefaultCallbacks"),
        SqlMigrationPrefix = section.String("sqlMigrationPrefix"),
        RepeatableSqlMigrationPrefix = section.String("repeatableSqlMigrationPrefix"),
        SqlMigrationSeparator = section.String("sqlMigrationSeparator"),
        SqlMigrationSuffixes = section.List("sqlMigrationSuffixes"),
        Encoding = section.String("encoding"),
        ValidateMigrationNaming = section.Flag("validateMigrationNaming"),
        PlaceholderReplacement = section.Flag("placeholderReplacement"),
        Placeholders = section.Map("placeholders"),
        PlaceholderPrefix = section.String("placeholderPrefix"),
        PlaceholderSuffix = section.String("placeholderSuffix"),
        ScriptPlaceholderPrefix = section.String("scriptPlaceholderPrefix"),
        ScriptPlaceholderSuffix = section.String("scriptPlaceholderSuffix"),
        Group = section.Flag("group"),
        Mixed = section.Flag("mixed"),
        ExecuteInTransaction = section.Flag("executeInTransaction"),
        LockRetryCount = section.Number("lockRetryCount"),
        InstalledBy = section.String("installedBy"),
        Target = section.String("target"),
        OutOfOrder = section.Flag("outOfOrder"),
        SkipExecutingMigrations = section.Flag("skipExecutingMigrations"),
        ValidateOnMigrate = section.Flag("validateOnMigrate"),
        IgnoreMigrationPatterns = section.List("ignoreMigrationPatterns"),
        CleanDisabled = section.Flag("cleanDisabled"),
        BaselineVersion = section.String("baselineVersion"),
        BaselineDescription = section.String("baselineDescription"),
        BaselineOnMigrate = section.Flag("baselineOnMigrate"),
    };

    private static void WriteSettings(TomlSection section, FlywaySettings settings)
    {
        section.Set("environment", settings.Environment);
        section.Set("defaultSchema", settings.DefaultSchema);
        section.Set("table", settings.Table);
        section.Set("createSchemas", settings.CreateSchemas);
        section.Set("locations", settings.Locations);
        section.Set("failOnMissingLocations", settings.FailOnMissingLocations);
        section.Set("jarDirs", settings.JarDirs);
        section.Set("resolvers", settings.Resolvers);
        section.Set("skipDefaultResolvers", settings.SkipDefaultResolvers);
        section.Set("callbacks", settings.Callbacks);
        section.Set("callbackLocations", settings.CallbackLocations);
        section.Set("skipDefaultCallbacks", settings.SkipDefaultCallbacks);
        section.Set("sqlMigrationPrefix", settings.SqlMigrationPrefix);
        section.Set("repeatableSqlMigrationPrefix", settings.RepeatableSqlMigrationPrefix);
        section.Set("sqlMigrationSeparator", settings.SqlMigrationSeparator);
        section.Set("sqlMigrationSuffixes", settings.SqlMigrationSuffixes);
        section.Set("encoding", settings.Encoding);
        section.Set("validateMigrationNaming", settings.ValidateMigrationNaming);
        section.Set("placeholderReplacement", settings.PlaceholderReplacement);
        section.Set("placeholders", settings.Placeholders);
        section.Set("placeholderPrefix", settings.PlaceholderPrefix);
        section.Set("placeholderSuffix", settings.PlaceholderSuffix);
        section.Set("scriptPlaceholderPrefix", settings.ScriptPlaceholderPrefix);
        section.Set("scriptPlaceholderSuffix", settings.ScriptPlaceholderSuffix);
        section.Set("group", settings.Group);
        section.Set("mixed", settings.Mixed);
        section.Set("executeInTransaction", settings.ExecuteInTransaction);
        section.Set("lockRetryCount", settings.LockRetryCount);
        section.Set("installedBy", settings.InstalledBy);
        section.Set("target", settings.Target);
        section.Set("outOfOrder", settings.OutOfOrder);
        section.Set("skipExecutingMigrations", settings.SkipExecutingMigrations);
        section.Set("validateOnMigrate", settings.ValidateOnMigrate);
        section.Set("ignoreMigrationPatterns", settings.IgnoreMigrationPatterns);
        section.Set("cleanDisabled", settings.CleanDisabled);
        section.Set("baselineVersion", settings.BaselineVersion);
        section.Set("baselineDescription", settings.BaselineDescription);
        section.Set("baselineOnMigrate", settings.BaselineOnMigrate);

        WriteAdditional(section, settings);
    }

    // A dotted name, such as sqlserver.kerberos.login.file, is a path of sections.
    private static void WriteAdditional(TomlSection section, FlywaySettings settings)
    {
        if (settings.AdditionalParameters is null)
        {
            return;
        }

        // The same rules as on the command line.
        FlywaySettings.ValidateNames(settings.AdditionalParameters.Keys, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        foreach (var pair in settings.AdditionalParameters)
        {
            var path = pair.Key.Split('.');

            if (IsKnownKey(path[0]))
            {
                throw new ArgumentException($"'{pair.Key}' has a property of its own, or belongs to an environment.");
            }

            var target = path.Take(path.Length - 1).Aggregate(section, (current, name) => current.Section(name));
            target.Set(path[path.Length - 1], pair.Value);
        }
    }

    private static bool IsKnownKey(string key) =>
        key.Equals(EnvironmentsSection, StringComparison.OrdinalIgnoreCase)
        || HasProperty(typeof(FlywayEnvironment), key)
        || (!key.Equals(nameof(FlywaySettings.AdditionalParameters), StringComparison.OrdinalIgnoreCase)
            && HasProperty(typeof(FlywaySettings), key));

    private static bool HasProperty(Type type, string name) => type.GetProperty(
        name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase)
        is not null;

    private static FlywayEnvironment ReadEnvironment(TomlSection section) => new()
    {
        Url = section.String("url"),
        User = section.String("user"),
        Password = section.String("password"),
        Driver = section.String("driver"),
        Schemas = section.List("schemas"),
        ConnectRetries = section.Number("connectRetries"),
        ConnectRetriesInterval = section.Number("connectRetriesInterval"),
        InitSql = section.String("initSql"),
        JdbcProperties = section.Map("jdbcProperties"),
    };

    private static void WriteEnvironment(TomlSection section, FlywayEnvironment environment)
    {
        section.Set("url", environment.Url);
        section.Set("user", environment.User);
        section.Set("password", environment.Password);
        section.Set("driver", environment.Driver);
        section.Set("schemas", environment.Schemas);
        section.Set("connectRetries", environment.ConnectRetries);
        section.Set("connectRetriesInterval", environment.ConnectRetriesInterval);
        section.Set("initSql", environment.InitSql);
        section.Set("jdbcProperties", environment.JdbcProperties);
    }
}
