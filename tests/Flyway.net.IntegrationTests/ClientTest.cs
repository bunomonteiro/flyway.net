using Flyway.net.Configuration;
using Flyway.net.Execution;
using Flyway.net.IntegrationTests.Infrastructure;
using Flyway.net.Results;

namespace Flyway.net.IntegrationTests;

/// <summary>Every command of the client against the real Flyway, locally and in Docker.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ClientTest : IDisposable
{
    private readonly PostgresFixture _postgres;
    private readonly TestFolder _folder = new("flyway-net-client-");

    public ClientTest(PostgresFixture postgres)
    {
        _postgres = postgres;
        _folder.AddFile("V1__create_person.sql", "CREATE TABLE person (id integer);");
        _folder.AddFile("R__person_ids.sql", "CREATE OR REPLACE VIEW person_ids AS SELECT id FROM person;");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    private FlywayClient Client(bool docker) => new(TestExecutor.Create(_postgres, _folder, docker));

    private async Task<(FlywayClient Client, FlywaySettings Settings, TestDatabase Database)> ArrangeAsync(bool docker)
    {
        var database = await _postgres.CreateDatabaseAsync(Token);

        return (Client(docker), _folder.Settings(docker, database), database);
    }

    private async Task<(FlywayClient Client, FlywaySettings Settings, TestDatabase Database)> ArrangeMigratedAsync(bool docker)
    {
        var arranged = await ArrangeAsync(docker);
        await arranged.Client.MigrateAsync(arranged.Settings, Token);

        return arranged;
    }

    private void ChangeTheAppliedMigration() =>
        _folder.AddFile("V1__create_person.sql", "CREATE TABLE person (id integer, name text);");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TestConnectionSucceeds(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeAsync(docker);

        // Act
        var result = await client.TestConnectionAsync(settings, Token);

        // Assert
        Assert.Single(result.SuccessfulConnections);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InfoListsPendingMigrations(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeAsync(docker);

        // Act
        var info = await client.InfoAsync(settings, Token);

        // Assert
        Assert.All(info.Migrations, migration => Assert.Null(migration.InstalledOn));
        Assert.Null(Assert.Single(info.Migrations, m => m.Category == "Repeatable").Version);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MigrateAppliesEveryMigration(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeAsync(docker);

        // Act
        var result = await client.MigrateAsync(settings, Token);

        // Assert
        Assert.Equal(2, result.MigrationsExecuted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InfoShowsAppliedMigrations(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeMigratedAsync(docker);

        // Act
        var info = await client.InfoAsync(settings, Token);

        // Assert
        Assert.Equal("1", info.SchemaVersion);
        Assert.All(info.Migrations, migration => Assert.NotNull(migration.InstalledOn));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidateAcceptsUnchangedMigrations(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeMigratedAsync(docker);

        // Act
        var result = await client.ValidateAsync(settings, Token);

        // Assert
        Assert.True(result.ValidationSuccessful);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidateReportsAChangedMigration(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeMigratedAsync(docker);
        ChangeTheAppliedMigration();

        // Act
        var result = await client.ValidateAsync(settings, Token);

        // Assert
        Assert.False(result.ValidationSuccessful);
        Assert.Equal("CHECKSUM_MISMATCH", Assert.Single(result.InvalidMigrations).ErrorDetails!.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RepairAlignsAChangedMigration(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeMigratedAsync(docker);
        ChangeTheAppliedMigration();

        // Act
        var result = await client.RepairAsync(settings, Token);

        // Assert
        Assert.Single(result.MigrationsAligned);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CleanEmptiesTheSchema(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeMigratedAsync(docker);

        // Act
        var result = await client.CleanAsync(settings with { CleanDisabled = false }, Token);

        // Assert
        Assert.Equal(["public"], result.SchemasCleaned);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BaselineRecordsTheVersion(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeAsync(docker);

        // Act
        var result = await client.BaselineAsync(settings with { BaselineVersion = "1.2" }, Token);

        // Assert
        Assert.True(result.SuccessfullyBaselined);
        Assert.Equal("1.2", result.BaselineVersion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VersionAndEnginesNeedNoDatabase(bool docker)
    {
        // Arrange
        var client = Client(docker);

        // Act
        var version = await client.VersionAsync(Token);
        var engines = await client.ListEnginesAsync(Token);

        // Assert
        Assert.Equal("13.15.0", version.FlywayVersion);
        Assert.Equal("13.15.0", engines.FlywayVersion);
        Assert.Contains(engines.Engines, engine => engine.Name == "PostgreSQL");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedMigrationCarriesThePartialResult(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeMigratedAsync(docker);
        _folder.AddFile("V2__broken.sql", "CREATE TABLE broken (;");

        // Act
        var exception = await Fails(client.MigrateAsync(settings, Token));

        // Assert
        Assert.Equal("FAILED_VERSIONED_MIGRATION", exception.ErrorCode);
        Assert.False(Assert.IsType<MigrateResult>(exception.PartialResult).Success);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BaselineOfAMigratedSchemaFails(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeMigratedAsync(docker);

        // Act
        var exception = await Fails(client.BaselineAsync(settings, Token));

        // Assert
        Assert.Null(exception.PartialResult);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CleanIsDisabledByDefault(bool docker)
    {
        // Arrange
        var (client, settings, database) = await ArrangeMigratedAsync(docker);

        // Act
        var exception = await Fails(client.CleanAsync(settings, Token));

        // Assert
        Assert.Contains("cleanDisabled", exception.Message);
        Assert.Equal("person", await _postgres.QueryAsync(database, "SELECT to_regclass('person')", Token));
    }

    [Theory]
    [InlineData(false, "info")]
    [InlineData(false, "testConnection")]
    [InlineData(false, "repair")]
    [InlineData(false, "validate")]
    [InlineData(true, "info")]
    [InlineData(true, "testConnection")]
    [InlineData(true, "repair")]
    [InlineData(true, "validate")]
    public async Task WrongPasswordIsAConnectionError(bool docker, string command)
    {
        // Arrange
        var (client, settings, _) = await ArrangeAsync(docker);
        var wrong = settings with { Password = "wrong" };

        // Act
        var exception = await Fails(command switch
        {
            "info" => client.InfoAsync(wrong, Token),
            "testConnection" => client.TestConnectionAsync(wrong, Token),
            "repair" => client.RepairAsync(wrong, Token),
            _ => client.ValidateAsync(wrong, Token),
        });

        // Assert
        Assert.Equal("DB_CONNECTION", exception.ErrorCode);
        Assert.Equal("28P01", exception.SqlState);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnknownParameterFails(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeAsync(docker);
        var unknown = settings with { AdditionalParameters = new Dictionary<string, string> { ["foo"] = "bar" } };

        // Act
        var exception = await Fails(client.InfoAsync(unknown, Token));

        // Assert
        Assert.Equal("CONFIGURATION", exception.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PaidParameterNeedsTheRedgateEdition(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeAsync(docker);
        var paid = settings with { AdditionalParameters = new Dictionary<string, string> { ["dryRunOutput"] = "x.sql" } };

        // Act
        var exception = await Fails(client.MigrateAsync(paid, Token));

        // Assert
        Assert.True(exception.RequiresRedgateEdition);
    }

    /// <summary>Flyway rejects a parameter it does not know, so this proves that every name is right.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FlywayAcceptsEverySetting(bool docker)
    {
        // Arrange
        var client = Client(docker);
        var database = await _postgres.CreateDatabaseAsync(Token);
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "jars"));
        _folder.AddFile("extra.toml", "[flyway]\n");
        _folder.AddFile("V2__application_name.sql", "CREATE TABLE seen AS SELECT current_setting('application_name') AS name;");
        var settings = _folder.Settings(docker, database) with
        {
            Driver = "org.postgresql.Driver",
            ConnectRetries = 1,
            InitSql = "SELECT 1",
            Schemas = ["public"],
            DefaultSchema = "public",
            Table = "history",
            CreateSchemas = true,
            FailOnMissingLocations = true,
            JarDirs = [$"{_folder.PathSeenBy(docker)}/jars"],
            SkipDefaultResolvers = false,
            CallbackLocations = [$"filesystem:{_folder.PathSeenBy(docker)}"],
            SkipDefaultCallbacks = false,
            SqlMigrationPrefix = "V",
            RepeatableSqlMigrationPrefix = "R",
            SqlMigrationSeparator = "__",
            SqlMigrationSuffixes = [".sql"],
            Encoding = "UTF-8",
            ValidateMigrationNaming = true,
            PlaceholderReplacement = true,
            Placeholders = new Dictionary<string, string> { ["name"] = "value" },
            PlaceholderPrefix = "${",
            PlaceholderSuffix = "}",
            ScriptPlaceholderPrefix = "FP__",
            ScriptPlaceholderSuffix = "__",
            Environment = "probe",
            JdbcProperties = new Dictionary<string, string> { ["ApplicationName"] = "flyway.net" },
            Group = false,
            Mixed = false,
            ExecuteInTransaction = true,
            LockRetryCount = 5,
            InstalledBy = "someone",
            Target = "latest",
            OutOfOrder = false,
            SkipExecutingMigrations = false,
            ValidateOnMigrate = true,
            IgnoreMigrationPatterns = ["*:pending"],
            CleanDisabled = true,
            BaselineVersion = "1",
            BaselineDescription = "base",
            BaselineOnMigrate = false,
            ConfigFiles = [$"{_folder.PathSeenBy(docker)}/extra.toml"],
            ConfigFileEncoding = "UTF-8",
            OutputFile = docker ? "/tmp/flyway.log" : Path.Combine(_folder.FullName, "flyway.log"),
        };

        // Act
        var migrate = await client.MigrateAsync(settings, Token);

        // Assert
        Assert.Equal(3, migrate.MigrationsExecuted);
        Assert.Equal("flyway.net", await _postgres.QueryAsync(database, "SELECT name FROM seen", Token));
        Assert.Equal("someone", await _postgres.QueryAsync(
            database, "SELECT DISTINCT installed_by FROM history WHERE version = '1'", Token));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DefaultSchemaHoldsTheHistory(bool docker)
    {
        // Arrange
        var (client, settings, database) = await ArrangeAsync(docker);

        // Act
        await client.MigrateAsync(settings with { DefaultSchema = "app" }, Token);

        // Assert
        Assert.Equal("app.flyway_schema_history|app.person", await _postgres.QueryAsync(
            database, "SELECT to_regclass('app.flyway_schema_history'), to_regclass('app.person')", Token));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CallbackLocationsAreRead(bool docker)
    {
        // Arrange
        var (client, settings, database) = await ArrangeAsync(docker);
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "hooks"));
        _folder.AddFile(Path.Combine("hooks", "afterMigrate.sql"), "CREATE TABLE hooked (i integer);");
        // Outside the locations of the migrations, which are scanned for callbacks too.
        _folder.AddFile(Path.Combine("hooks", "beforeMigrate.sql"), "SELECT 1;");
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "scripts"));
        _folder.AddFile(Path.Combine("scripts", "V1__one.sql"), "SELECT 1;");
        var root = _folder.PathSeenBy(docker);

        // Act
        await client.MigrateAsync(
            settings with { Locations = [$"filesystem:{root}/scripts"], CallbackLocations = [$"filesystem:{root}/hooks"] },
            Token);

        // Assert
        Assert.Equal("hooked", await _postgres.QueryAsync(database, "SELECT to_regclass('hooked')", Token));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DebugAddsToTheLogWithoutThePassword(bool docker)
    {
        // Arrange
        var (client, settings, database) = await ArrangeAsync(docker);

        // Act
        var result = await client.MigrateAsync(settings with { Debug = true }, Token);

        // Assert
        Assert.Contains(result.Log, entry => entry.Level == "DEBUG");
        Assert.DoesNotContain(result.Log, entry => entry.Message.Contains(database.Password));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NoIgnorePatternsOverridesTheFile(bool docker)
    {
        // Arrange
        var (client, settings, _) = await ArrangeAsync(docker);
        _folder.AddFile("lenient.toml", "[flyway]\nignoreMigrationPatterns = [\"*:pending\"]\n");
        var lenient = settings with { ConfigFiles = [$"{_folder.PathSeenBy(docker)}/lenient.toml"] };

        // Act
        var result = await client.ValidateAsync(lenient with { IgnoreMigrationPatterns = [] }, Token);

        // Assert
        Assert.False(result.ValidationSuccessful);
    }

    /// <summary>These two need classes of the user: naming a missing one shows that Flyway tries to load it.</summary>
    [Theory]
    [InlineData(false, "resolvers", false)]
    [InlineData(false, "callbacks", false)]
    [InlineData(true, "resolvers", false)]
    [InlineData(true, "callbacks", false)]
    [InlineData(false, "resolvers", true)]
    [InlineData(false, "callbacks", true)]
    [InlineData(true, "resolvers", true)]
    [InlineData(true, "callbacks", true)]
    public async Task FlywayLoadsTheClassesThatAreNamed(bool docker, string setting, bool inTheFile)
    {
        // Arrange
        var (client, settings, _) = await ArrangeAsync(docker);
        var classes = setting == "resolvers"
            ? new FlywaySettings { Resolvers = ["com.example.Missing"] }
            : new FlywaySettings { Callbacks = ["com.example.Missing"] };

        if (inTheFile)
        {
            new FlywayConfiguration { Settings = classes }.Save(Path.Combine(_folder.FullName, "classes.toml"));
            settings = settings with { ConfigFiles = [$"{_folder.PathSeenBy(docker)}/classes.toml"] };
        }
        else
        {
            settings = settings with { Resolvers = classes.Resolvers, Callbacks = classes.Callbacks };
        }

        // Act
        var exception = await Fails(client.InfoAsync(settings, Token));

        // Assert
        Assert.Contains("com.example.Missing", exception.Message);
    }

    private static Task<FlywayException> Fails(Task command) => Assert.ThrowsAsync<FlywayException>(() => command);

}
