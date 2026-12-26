using Flyway.net.Execution;
using Flyway.net.Execution.Docker;
using Flyway.net.Execution.Local;
using Flyway.net.IntegrationTests.Infrastructure;
using Flyway.net.Results;

namespace Flyway.net.IntegrationTests;

/// <summary>Every command of the client against the real Flyway, locally and in Docker.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ClientTest : IDisposable
{
    private readonly PostgresFixture _postgres;
    private readonly DirectoryInfo _folder = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"flyway-net-client-{Guid.NewGuid():N}"));

    public ClientTest(PostgresFixture postgres)
    {
        _postgres = postgres;
        AddFile("V1__create_person.sql", "CREATE TABLE person (id integer);");
        AddFile("R__person_ids.sql", "CREATE OR REPLACE VIEW person_ids AS SELECT id FROM person;");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Delete(recursive: true);

    private void AddFile(string name, string content) => File.WriteAllText(Path.Combine(_folder.FullName, name), content);

    private FlywayClient Client(bool docker) => new(docker
        ? new DockerFlywayExecutor(new DockerOptions { Network = _postgres.NetworkName, SqlDirectory = _folder.FullName })
        : new IsolatedExecutor(
            new LocalFlywayExecutor(new FlywayInstallation(FlywayHome.Locate())) { WorkingDirectory = _folder.FullName }));

    /// <summary>The folder of the test, as Flyway sees it.</summary>
    private string Root(bool docker) => docker ? "/flyway/sql" : _folder.FullName;

    private FlywaySettings Settings(bool docker, TestDatabase database) => new()
    {
        Url = docker ? database.NetworkJdbcUrl : database.JdbcUrl,
        User = database.User,
        Password = database.Password,
        Locations = [$"filesystem:{Root(docker)}"],
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CommandsSucceed(bool docker)
    {
        var client = Client(docker);
        var settings = Settings(docker, await _postgres.CreateDatabaseAsync(Token));

        Assert.Single((await client.TestConnectionAsync(settings, Token)).SuccessfulConnections);

        var pending = await client.InfoAsync(settings, Token);
        Assert.All(pending.Migrations, migration => Assert.Null(migration.InstalledOn));
        Assert.Null(Assert.Single(pending.Migrations, m => m.Category == "Repeatable").Version);

        Assert.Equal(2, (await client.MigrateAsync(settings, Token)).MigrationsExecuted);

        var applied = await client.InfoAsync(settings, Token);
        Assert.Equal("1", applied.SchemaVersion);
        Assert.All(applied.Migrations, migration => Assert.NotNull(migration.InstalledOn));

        Assert.True((await client.ValidateAsync(settings, Token)).ValidationSuccessful);

        AddFile("V1__create_person.sql", "CREATE TABLE person (id integer, name text);");
        var invalid = await client.ValidateAsync(settings, Token);
        Assert.False(invalid.ValidationSuccessful);
        Assert.Equal("CHECKSUM_MISMATCH", Assert.Single(invalid.InvalidMigrations).ErrorDetails!.ErrorCode);

        Assert.Single((await client.RepairAsync(settings, Token)).MigrationsAligned);

        var cleaned = await client.CleanAsync(settings with { CleanDisabled = false }, Token);
        Assert.Equal(["public"], cleaned.SchemasCleaned);

        var baseline = await client.BaselineAsync(settings with { BaselineVersion = "1.2" }, Token);
        Assert.True(baseline.SuccessfullyBaselined);
        Assert.Equal("1.2", baseline.BaselineVersion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VersionAndEnginesNeedNoDatabase(bool docker)
    {
        var client = Client(docker);

        var version = await client.VersionAsync(Token);
        var engines = await client.ListEnginesAsync(Token);

        Assert.Equal("13.15.0", version.FlywayVersion);
        Assert.Equal("13.15.0", engines.FlywayVersion);
        Assert.Contains(engines.Engines, engine => engine.Name == "PostgreSQL");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CommandsFail(bool docker)
    {
        var client = Client(docker);
        var database = await _postgres.CreateDatabaseAsync(Token);
        var settings = Settings(docker, database);
        var wrong = settings with { Password = "wrong" };
        await client.MigrateAsync(settings, Token);
        AddFile("V2__broken.sql", "CREATE TABLE broken (;");

        var migrate = await Fails(client.MigrateAsync(settings, Token));
        Assert.Equal("FAILED_VERSIONED_MIGRATION", migrate.ErrorCode);
        Assert.False(Assert.IsType<MigrateResult>(migrate.PartialResult).Success);

        var baseline = await Fails(client.BaselineAsync(settings, Token));
        Assert.Null(baseline.PartialResult);

        // Clean is disabled unless asked otherwise, and leaves the database alone.
        var clean = await Fails(client.CleanAsync(settings, Token));
        Assert.Contains("cleanDisabled", clean.Message);
        Assert.Equal("person", await _postgres.QueryAsync(database, "SELECT to_regclass('person')", Token));

        Assert.Equal("28P01", (await Fails(client.InfoAsync(wrong, Token))).SqlState);
        Assert.Equal("DB_CONNECTION", (await Fails(client.TestConnectionAsync(wrong, Token))).ErrorCode);
        Assert.Equal("DB_CONNECTION", (await Fails(client.RepairAsync(wrong, Token))).ErrorCode);
        Assert.Equal("DB_CONNECTION", (await Fails(client.ValidateAsync(wrong, Token))).ErrorCode);

        var unknown = settings with { AdditionalParameters = new Dictionary<string, string> { ["foo"] = "bar" } };
        Assert.Equal("CONFIGURATION", (await Fails(client.InfoAsync(unknown, Token))).ErrorCode);

        var paid = settings with { AdditionalParameters = new Dictionary<string, string> { ["dryRunOutput"] = "x.sql" } };
        Assert.True((await Fails(client.MigrateAsync(paid, Token))).RequiresRedgateEdition);
    }

    /// <summary>Flyway rejects a parameter it does not know, so this proves that every name is right.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FlywayAcceptsEverySetting(bool docker)
    {
        var client = Client(docker);
        var database = await _postgres.CreateDatabaseAsync(Token);
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "jars"));
        AddFile("extra.toml", "[flyway]\n");
        AddFile("V2__application_name.sql", "CREATE TABLE seen AS SELECT current_setting('application_name') AS name;");
        var settings = Settings(docker, database) with
        {
            Driver = "org.postgresql.Driver",
            ConnectRetries = 1,
            InitSql = "SELECT 1",
            Schemas = ["public"],
            Table = "history",
            CreateSchemas = true,
            FailOnMissingLocations = true,
            JarDirs = [$"{Root(docker)}/jars"],
            SkipDefaultResolvers = false,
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
            ConfigFiles = [$"{Root(docker)}/extra.toml"],
            ConfigFileEncoding = "UTF-8",
            OutputFile = docker ? "/tmp/flyway.log" : Path.Combine(_folder.FullName, "flyway.log"),
        };

        var migrate = await client.MigrateAsync(settings, Token);

        Assert.Equal(3, migrate.MigrationsExecuted);
        Assert.Equal("flyway.net", await _postgres.QueryAsync(database, "SELECT name FROM seen", Token));
        Assert.Equal("someone", await _postgres.QueryAsync(
            database, "SELECT DISTINCT installed_by FROM history WHERE version = '1'", Token));

        // These two need classes of the user, so the failure has to be about the class, not about the name.
        foreach (var missing in new[]
        {
            settings with { Resolvers = ["com.example.Resolver"] },
            settings with { Callbacks = ["com.example.Callback"] },
        })
        {
            try
            {
                await client.InfoAsync(missing, Token);
            }
            catch (FlywayException exception)
            {
                Assert.DoesNotContain("Unknown", exception.Message);
            }
        }
    }

    private static Task<FlywayException> Fails(Task command) => Assert.ThrowsAsync<FlywayException>(() => command);

    /// <summary>Keeps the FLYWAY_* variables of the machine out of the local runs.</summary>
    private sealed class IsolatedExecutor(IFlywayExecutor executor) : IFlywayExecutor
    {
        public Task<FlywayExecutionResult> ExecuteAsync(FlywayExecutionRequest request, CancellationToken cancellationToken = default) =>
            executor.ExecuteAsync(
                new FlywayExecutionRequest(request.Arguments)
                {
                    Password = request.Password,
                    EnvironmentVariables = FlywayCli.IsolatedEnvironment(),
                },
                cancellationToken);
    }
}
