using Flyway.net.Configuration;
using Flyway.net.Execution;
using Flyway.net.IntegrationTests.Infrastructure;

namespace Flyway.net.IntegrationTests;

/// <summary>Files written by the library, used by the real Flyway.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ConfigurationFileTest : IDisposable
{
    private const string PasswordVariable = "FLYWAY_NET_TEST_PASSWORD";

    private readonly PostgresFixture _postgres;
    private readonly TestFolder _folder = new("flyway-net-toml-");

    public ConfigurationFileTest(PostgresFixture postgres)
    {
        _postgres = postgres;
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "jars"));
        _folder.AddFile("V1__create_person.sql", "CREATE TABLE ${table_name} (id integer);");
        _folder.AddFile(
            "V2__session.sql",
            "CREATE TABLE seen AS SELECT current_setting('application_name') AS name, " +
            "current_setting('statement_timeout') AS timeout, current_schema() AS schema;");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    // The password is not in the file: Flyway takes it from this variable.
    private FlywayClient Client(bool docker, TestDatabase database) =>
        new(TestExecutor.Create(_postgres, _folder, docker, (PasswordVariable, database.Password)));

    /// <summary>Saves a file using everything it can hold and returns the settings that point to it.</summary>
    private FlywaySettings SaveFile(bool docker, TestDatabase database)
    {
        var root = _folder.PathSeenBy(docker);
        var configuration = new FlywayConfiguration
        {
            Settings = new FlywaySettings
            {
                Environment = "probe",
                DefaultSchema = "app",
                Table = "history",
                CreateSchemas = true,
                Locations = [$"filesystem:{root}"],
                FailOnMissingLocations = true,
                JarDirs = [$"{root}/jars"],
                SkipDefaultResolvers = false,
                CallbackLocations = [$"filesystem:{root}"],
                SkipDefaultCallbacks = false,
                SqlMigrationPrefix = "V",
                RepeatableSqlMigrationPrefix = "R",
                SqlMigrationSeparator = "__",
                SqlMigrationSuffixes = [".sql"],
                Encoding = "UTF-8",
                ValidateMigrationNaming = true,
                PlaceholderReplacement = true,
                Placeholders = new Dictionary<string, string> { ["table_name"] = "person" },
                PlaceholderPrefix = "${",
                PlaceholderSuffix = "}",
                ScriptPlaceholderPrefix = "FP__",
                ScriptPlaceholderSuffix = "__",
                Group = false,
                Mixed = false,
                ExecuteInTransaction = true,
                LockRetryCount = 5,
                InstalledBy = "from the file",
                Target = "latest",
                OutOfOrder = false,
                SkipExecutingMigrations = false,
                ValidateOnMigrate = true,
                IgnoreMigrationPatterns = ["*:pending"],
                CleanDisabled = true,
                BaselineVersion = "0",
                BaselineDescription = "base",
                BaselineOnMigrate = false,
            },
        };
        configuration.Environments["probe"] = new FlywayEnvironment
        {
            Url = docker ? database.NetworkJdbcUrl : database.JdbcUrl,
            User = database.User,
            Password = "${env." + PasswordVariable + "}",
            Driver = "org.postgresql.Driver",
            Schemas = ["app"],
            ConnectRetries = 1,
            ConnectRetriesInterval = 2,
            InitSql = "SET statement_timeout = '123s'",
            JdbcProperties = new Dictionary<string, string> { ["ApplicationName"] = "from toml" },
        };
        configuration.Save(Path.Combine(_folder.FullName, "generated.toml"));

        return new FlywaySettings { ConfigFiles = [$"{root}/generated.toml"] };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FlywayMigratesWithAGeneratedFile(bool docker)
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        var client = Client(docker, database);
        var settings = SaveFile(docker, database);

        // Act
        var migrate = await client.MigrateAsync(settings, Token);

        // Assert
        Assert.Equal(2, migrate.MigrationsExecuted);
        // A key that Flyway does not know in an environment is only warned about.
        Assert.DoesNotContain(migrate.Log, entry => entry.Message.Contains("Unknown parameters"));
        // Flyway ignores unknown keys of an environment without a word, so look at their effect.
        Assert.Equal(
            "from toml|123s|app",
            await _postgres.QueryAsync(database, "SELECT name, timeout, schema FROM app.seen", Token));
        Assert.Equal(
            "from the file",
            await _postgres.QueryAsync(database, "SELECT DISTINCT installed_by FROM app.history WHERE version = '1'", Token));
        Assert.Equal("app.person", await _postgres.QueryAsync(database, "SELECT to_regclass('app.person')", Token));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FlywayAcceptsAListGivenAsAnAdditionalParameter(bool docker)
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        var client = Client(docker, database);
        var settings = SaveFile(docker, database);
        var path = Path.Combine(_folder.FullName, "generated.toml");
        var configuration = FlywayConfiguration.Load(path);
        configuration.Settings = configuration.Settings with
        {
            AdditionalParameters = new Dictionary<string, string> { ["loggers"] = "slf4j" },
        };
        configuration.Save(path);

        // Act
        var migrate = await client.MigrateAsync(settings, Token);

        // Assert
        Assert.Equal(2, migrate.MigrationsExecuted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SettingsTakePrecedenceOverTheFile(bool docker)
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        var client = Client(docker, database);
        var settings = SaveFile(docker, database) with
        {
            InstalledBy = "from the settings",
            Placeholders = new Dictionary<string, string> { ["table_name"] = "other" },
        };

        // Act
        await client.MigrateAsync(settings, Token);

        // Assert
        Assert.Equal(
            "from the settings",
            await _postgres.QueryAsync(database, "SELECT DISTINCT installed_by FROM app.history WHERE version = '1'", Token));
        Assert.Equal("app.other", await _postgres.QueryAsync(database, "SELECT to_regclass('app.other')", Token));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SettingsChooseTheEnvironment(bool docker)
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        var client = Client(docker, database);
        var settings = SaveFile(docker, database) with { Environment = "second" };
        var path = Path.Combine(_folder.FullName, "generated.toml");
        var configuration = FlywayConfiguration.Load(path);
        configuration.Environments["second"] = configuration.Environments["probe"] with { Schemas = ["elsewhere"] };
        // It would take precedence over the schemas of the environment.
        configuration.Settings = configuration.Settings with { DefaultSchema = null };
        configuration.Save(path);

        // Act
        await client.MigrateAsync(settings, Token);

        // Assert
        Assert.Equal("elsewhere.person", await _postgres.QueryAsync(database, "SELECT to_regclass('elsewhere.person')", Token));
    }

}
