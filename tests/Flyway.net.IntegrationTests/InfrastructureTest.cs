using Flyway.net.IntegrationTests.Infrastructure;

namespace Flyway.net.IntegrationTests;

[Collection(PostgresCollection.Name)]
public class InfrastructureTest(PostgresFixture postgres)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task InfoRunsAgainstAFreshDatabase()
    {
        // Arrange
        var database = await postgres.CreateDatabaseAsync(Token);

        // Act
        var result = await FlywayCli.RunAsync(database, "info", "basic", Token);

        // Assert
        Assert.Equal(0, result.ExitCode);
        var json = result.Json();
        Assert.Equal(database.Name, json.GetProperty("database").GetString());
        Assert.True(json.GetProperty("allSchemasEmpty").GetBoolean());
        Assert.Equal(
            ["Pending", "Pending"],
            json.GetProperty("migrations").EnumerateArray().Select(m => m.GetProperty("state").GetString()));
    }

    [Fact]
    public async Task BasicMigrationsApply()
    {
        // Arrange
        var database = await postgres.CreateDatabaseAsync(Token);

        // Act
        var result = await FlywayCli.RunAsync(database, "migrate", "basic", Token);

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(2, result.Json().GetProperty("migrationsExecuted").GetInt32());
    }

    [Fact]
    public async Task BrokenMigrationFails()
    {
        // Arrange
        var database = await postgres.CreateDatabaseAsync(Token);

        // Act
        var result = await FlywayCli.RunAsync(database, "migrate", "broken", Token);

        // Assert
        Assert.Equal(1, result.ExitCode);
        var json = result.Json();
        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("FAILED_VERSIONED_MIGRATION", json.GetProperty("error").GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task PlaceholderMigrationApplies()
    {
        // Arrange
        var database = await postgres.CreateDatabaseAsync(Token);

        // Act
        var result = await FlywayCli.RunAsync(
            database, "migrate", "placeholder", Token, "-placeholders.table_name=from_placeholder");

        // Assert
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(1, result.Json().GetProperty("migrationsExecuted").GetInt32());
    }
}
