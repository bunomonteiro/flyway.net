using Flyway.net.Configuration;
using Flyway.net.Execution;
using Flyway.net.Execution.Docker;
using Flyway.net.Execution.Local;
using Flyway.net.IntegrationTests.Infrastructure;

namespace Flyway.net.IntegrationTests;

/// <summary>Files written by the library, used by the real Flyway.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ConfigurationFileTest : IDisposable
{
    private const string PasswordVariable = "FLYWAY_NET_TEST_PASSWORD";

    private readonly PostgresFixture _postgres;
    private readonly DirectoryInfo _folder = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"flyway-net-toml-{Guid.NewGuid():N}"));

    public ConfigurationFileTest(PostgresFixture postgres)
    {
        _postgres = postgres;
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "jars"));
        AddFile("V1__create_person.sql", "CREATE TABLE ${table_name} (id integer);");
        AddFile(
            "V2__session.sql",
            "CREATE TABLE seen AS SELECT current_setting('application_name') AS name, " +
            "current_setting('statement_timeout') AS timeout, current_schema() AS schema;");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Delete(recursive: true);

    private void AddFile(string name, string content) => File.WriteAllText(Path.Combine(_folder.FullName, name), content);

    private string Root(bool docker) => docker ? "/flyway/sql" : _folder.FullName;

    private FlywayClient Client(bool docker, TestDatabase database)
    {
        // The password is not in the file: Flyway takes it from this variable.
        IFlywayExecutor executor = docker
            ? new DockerFlywayExecutor(new DockerOptions { Network = _postgres.NetworkName, SqlDirectory = _folder.FullName })
            : new LocalFlywayExecutor(new FlywayInstallation(FlywayHome.Locate())) { WorkingDirectory = _folder.FullName };

        var environment = docker ? new Dictionary<string, string?>() : FlywayCli.IsolatedEnvironment();
        environment[PasswordVariable] = database.Password;

        return new FlywayClient(new WithEnvironment(executor, environment));
    }

    /// <summary>Saves a file using everything it can hold and returns the settings that point to it.</summary>
    private FlywaySettings SaveFile(bool docker, TestDatabase database)
    {
        var root = Root(docker);
        var configuration = new FlywayConfiguration
        {
            Settings = new FlywaySettings
            {
                Environment = "probe",
                Table = "history",
                CreateSchemas = true,
                Locations = [$"filesystem:{root}"],
                FailOnMissingLocations = true,
                JarDirs = [$"{root}/jars"],
                SkipDefaultResolvers = false,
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
            InitSql = "SET statement_timeout = '123s'",
            JarDirs = [$"{root}/jars"],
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
        configuration.Save(path);

        // Act
        await client.MigrateAsync(settings, Token);

        // Assert
        Assert.Equal("elsewhere.person", await _postgres.QueryAsync(database, "SELECT to_regclass('elsewhere.person')", Token));
    }

    private sealed class WithEnvironment(IFlywayExecutor executor, Dictionary<string, string?> environment) : IFlywayExecutor
    {
        public Task<FlywayExecutionResult> ExecuteAsync(FlywayExecutionRequest request, CancellationToken cancellationToken = default) =>
            executor.ExecuteAsync(
                new FlywayExecutionRequest(request.Arguments)
                {
                    Password = request.Password,
                    EnvironmentVariables = environment,
                },
                cancellationToken);
    }
}
