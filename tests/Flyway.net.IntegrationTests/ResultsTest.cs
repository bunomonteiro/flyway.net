using Flyway.net.Execution;
using Flyway.net.Execution.Docker;
using Flyway.net.Execution.Local;
using Flyway.net.IntegrationTests.Infrastructure;
using Flyway.net.Results;

namespace Flyway.net.IntegrationTests;

/// <summary>Typed results from the real Flyway, locally and in Docker.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ResultsTest : IDisposable
{
    private readonly PostgresFixture _postgres;
    private readonly DirectoryInfo _migrations = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"flyway-net-results-{Guid.NewGuid():N}"));

    public ResultsTest(PostgresFixture postgres)
    {
        _postgres = postgres;
        AddMigration("V1__create_person.sql", "CREATE TABLE person (id integer);");
        AddMigration("R__person_ids.sql", "CREATE OR REPLACE VIEW person_ids AS SELECT id FROM person;");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _migrations.Delete(recursive: true);

    private void AddMigration(string name, string sql) =>
        File.WriteAllText(Path.Combine(_migrations.FullName, name), sql);

    private Task<T> RunAsync<T>(bool docker, TestDatabase database, string command, params string[] extraArguments)
        where T : FlywayResult
    {
        IFlywayExecutor executor = docker
            ? new DockerFlywayExecutor(new DockerOptions { Network = _postgres.NetworkName, SqlDirectory = _migrations.FullName })
            : new LocalFlywayExecutor(new FlywayInstallation(FlywayHome.Locate())) { WorkingDirectory = _migrations.FullName };

        var arguments = new List<string>
        {
            $"-url={(docker ? database.NetworkJdbcUrl : database.JdbcUrl)}",
            $"-user={database.User}",
            $"-locations=filesystem:{(docker ? "/flyway/sql" : _migrations.FullName)}",
        };
        arguments.AddRange(extraArguments);

        return new FlywayCommandRunner(executor).RunAsync<T>(
            command,
            arguments,
            database.Password,
            docker ? null : FlywayCli.IsolatedEnvironment(),
            Token);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CommandsReturnTypedResults(bool docker)
    {
        var database = await _postgres.CreateDatabaseAsync(Token);

        Assert.Single((await RunAsync<TestConnectionResult>(docker, database, "testConnection")).SuccessfulConnections);

        var pending = await RunAsync<InfoResult>(docker, database, "info");
        Assert.All(pending.Migrations, migration => Assert.Null(migration.InstalledOn));
        Assert.Null(Assert.Single(pending.Migrations, m => m.Category == "Repeatable").Version);

        Assert.Equal(2, (await RunAsync<MigrateResult>(docker, database, "migrate")).MigrationsExecuted);

        var applied = await RunAsync<InfoResult>(docker, database, "info");
        Assert.Equal("1", applied.SchemaVersion);
        Assert.All(applied.Migrations, migration => Assert.NotNull(migration.InstalledOn));

        Assert.True((await RunAsync<ValidateResult>(docker, database, "validate")).ValidationSuccessful);

        AddMigration("V1__create_person.sql", "CREATE TABLE person (id integer, name text);");
        var invalid = await RunAsync<ValidateResult>(docker, database, "validate");
        Assert.False(invalid.ValidationSuccessful);
        Assert.Equal("CHECKSUM_MISMATCH", Assert.Single(invalid.InvalidMigrations).ErrorDetails!.ErrorCode);

        Assert.Single((await RunAsync<RepairResult>(docker, database, "repair")).MigrationsAligned);

        var cleaned = await RunAsync<CleanResult>(docker, database, "clean", "-cleanDisabled=false");
        Assert.Equal(["public"], cleaned.SchemasCleaned);

        Assert.True((await RunAsync<BaselineResult>(docker, database, "baseline")).SuccessfullyBaselined);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailuresBecomeExceptions(bool docker)
    {
        var database = await _postgres.CreateDatabaseAsync(Token);
        await RunAsync<MigrateResult>(docker, database, "migrate");
        AddMigration("V2__broken.sql", "CREATE TABLE broken (;");

        var migrate = await Assert.ThrowsAsync<FlywayException>(
            () => RunAsync<MigrateResult>(docker, database, "migrate"));
        Assert.Equal("FAILED_VERSIONED_MIGRATION", migrate.ErrorCode);
        Assert.False(Assert.IsType<MigrateResult>(migrate.PartialResult).Success);

        var baseline = await Assert.ThrowsAsync<FlywayException>(
            () => RunAsync<BaselineResult>(docker, database, "baseline"));
        Assert.Equal(1, baseline.ExitCode);
        Assert.Null(baseline.PartialResult);

        var connection = await Assert.ThrowsAsync<FlywayException>(
            () => RunAsync<InfoResult>(docker, database.WithCredentials(database.User, "wrong"), "info"));
        Assert.Equal("DB_CONNECTION", connection.ErrorCode);
        Assert.Equal("28P01", connection.SqlState);

        var paid = await Assert.ThrowsAsync<FlywayException>(
            () => RunAsync<MigrateResult>(docker, database, "undo"));
        Assert.True(paid.RequiresRedgateEdition);
    }
}
