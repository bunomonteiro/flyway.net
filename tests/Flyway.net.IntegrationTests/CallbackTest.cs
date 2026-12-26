using Flyway.net.Execution;
using Flyway.net.IntegrationTests.Infrastructure;
using Flyway.net.Results;

namespace Flyway.net.IntegrationTests;

/// <summary>Callbacks that write tables and messages, which confused the text parser of 1.x.</summary>
[Collection(PostgresCollection.Name)]
public sealed class CallbackTest : IDisposable
{
    private readonly PostgresFixture _postgres;
    private readonly TestFolder _folder = new("flyway-net-callbacks-");

    public CallbackTest(PostgresFixture postgres)
    {
        _postgres = postgres;
        _folder.AddFile("V1__table.sql", "CREATE TABLE t (i integer); SELECT 42 AS from_migration;");

        foreach (var callback in new[] { "beforeMigrate", "afterMigrate", "beforeInfo" })
        {
            _folder.AddFile(
                $"{callback}.sql",
                $"CREATE TABLE IF NOT EXISTS ran_{callback} (i integer);\n" +
                $"SELECT 'selected by {callback}' AS callback_column, '+--| {{' AS looks_like_a_table;\n" +
                $"DO $$ BEGIN RAISE NOTICE 'noticed by {callback}'; END $$;");
        }
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    private (IFlywayExecutor Executor, FlywaySettings Settings) Arrange(bool docker, TestDatabase database) =>
        (TestExecutor.Create(_postgres, _folder, docker), _folder.Settings(docker, database));

    private Task<string> CallbacksRunAsync(TestDatabase database) => _postgres.QueryAsync(
        database, "SELECT count(*) FROM pg_tables WHERE tablename LIKE 'ran\\_%'", Token);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TablesFromCallbacksDoNotReachTheResult(bool docker)
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        var (executor, settings) = Arrange(docker, database);
        var flyway = new FlywayClient(executor);

        // Act
        var migrate = await flyway.MigrateAsync(settings, Token);
        var info = await flyway.InfoAsync(settings, Token);

        // Assert
        Assert.Equal(1, migrate.MigrationsExecuted);
        Assert.Equal("Success", Assert.Single(info.Migrations).State);
        Assert.Equal("3", await CallbacksRunAsync(database));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DefaultCallbacksCanBeSkipped(bool docker)
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        var (executor, settings) = Arrange(docker, database);
        var flyway = new FlywayClient(executor);

        // Act
        await flyway.MigrateAsync(settings with { SkipDefaultCallbacks = true }, Token);
        await flyway.InfoAsync(settings with { SkipDefaultCallbacks = true }, Token);

        // Assert
        Assert.Equal("0", await CallbacksRunAsync(database));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResultCarriesWhatCallbacksWrite(bool docker)
    {
        // Arrange
        _folder.AddFile("afterEachMigrate.sql", "SELECT 'a\u00e7\u00e3o' AS accented;\nDO $$ BEGIN RAISE WARNING 'careful'; END $$;");
        var database = await _postgres.CreateDatabaseAsync(Token);
        var (executor, settings) = Arrange(docker, database);

        // Act
        var migrate = await new FlywayClient(executor).MigrateAsync(settings, Token);

        // Assert
        Assert.Contains(migrate.Log, entry => entry.Message.Contains("selected by afterMigrate"));
        Assert.Contains(migrate.Log, entry => entry.Message.Contains("noticed by afterMigrate"));
        Assert.Contains(migrate.Log, entry => entry.Message.Contains("a\u00e7\u00e3o"));
        Assert.Contains(migrate.Log, entry => entry.Level == "WARN" && entry.Message.Contains("careful"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailureCarriesWhatCallbacksWrote(bool docker)
    {
        // Arrange
        _folder.AddFile("V2__broken.sql", "SELEC 1;");
        var database = await _postgres.CreateDatabaseAsync(Token);
        var (executor, settings) = Arrange(docker, database);

        // Act
        var exception = await Assert.ThrowsAsync<FlywayException>(
            () => new FlywayClient(executor).MigrateAsync(settings, Token));

        // Assert
        Assert.Contains(exception.Log, entry => entry.Message.Contains("selected by beforeMigrate"));
        Assert.Equal(exception.Log, exception.PartialResult!.Log);
    }

}
