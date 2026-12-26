using System.Globalization;
using Flyway.net.Execution;
using Flyway.net.IntegrationTests.Infrastructure;
using Flyway.net.Results;

namespace Flyway.net.IntegrationTests;

/// <summary>
/// The history, which 1.x read from a table that <c>migrate</c> never printed, against what
/// <c>flyway_schema_history</c> really holds. No callbacks are involved.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class HistoryTest : IDisposable
{
    private readonly PostgresFixture _postgres;
    private readonly TestFolder _folder = new("flyway-net-history-");

    public HistoryTest(PostgresFixture postgres)
    {
        _postgres = postgres;
        _folder.AddFile("V001.01__create_table.sql", "CREATE TABLE t (i integer);");
        _folder.AddFile("V001.02__add_row.sql", "INSERT INTO t VALUES (1);");
        _folder.AddFile("R__view.sql", "CREATE OR REPLACE VIEW v AS SELECT i FROM t;");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    // The environment of the local conf/flyway.toml is replaced by these settings.
    private (FlywayClient Flyway, FlywaySettings Settings) Arrange(bool docker, TestDatabase database) =>
        (new FlywayClient(TestExecutor.Create(_postgres, _folder, docker)), _folder.Settings(docker, database));

    /// <summary>version|description|type|script|installed_by|execution_time|success</summary>
    private async Task<string[]> TableAsync(TestDatabase database) => (await _postgres.QueryAsync(
            database,
            "SELECT coalesce(version, ''), description, type, script, installed_by, execution_time, success " +
            "FROM flyway_schema_history ORDER BY installed_rank",
            Token))
        .Split('\n')
        .Select(row => row.TrimEnd('\r'))
        .ToArray();

    private static string Row(MigrationInfo migration) => string.Join(
        "|",
        migration.Version,
        migration.Description,
        migration.Type,
        Path.GetFileName(migration.Filepath),
        migration.InstalledBy,
        migration.ExecutionTime.ToString(CultureInfo.InvariantCulture),
        migration.State == "Success" ? "t" : "f");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MigrateAndInfoMatchTheSchemaHistoryTable(bool docker)
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        var (flyway, settings) = Arrange(docker, database);
        var before = DateTimeOffset.UtcNow.AddMinutes(-5);

        // Act
        var migrate = await flyway.MigrateAsync(settings, Token);
        var info = await flyway.InfoAsync(settings, Token);

        // Assert
        var table = await TableAsync(database);
        Assert.Equal(3, table.Length);
        Assert.Equal(table, info.Migrations.Select(Row));
        Assert.Equal(
            table.Select(row => row.Split('|')).Select(column => $"{column[0]}|{column[1]}|{column[3]}"),
            migrate.Migrations.Select(m => $"{m.Version}|{m.Description}|{Path.GetFileName(m.Filepath)}"));
        // A time zone mistake would be off by hours.
        Assert.All(info.Migrations, m => Assert.InRange(m.InstalledOn!.Value, before, DateTimeOffset.UtcNow.AddMinutes(5)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HistoryOfADeletedScriptIsStillReported(bool docker)
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        var (flyway, settings) = Arrange(docker, database);
        await flyway.MigrateAsync(settings, Token);
        File.Delete(Path.Combine(_folder.FullName, "V001.01__create_table.sql"));

        // Act
        var info = await flyway.InfoAsync(settings, Token);

        // Assert
        var missing = info.Migrations[0];
        Assert.Equal(3, info.Migrations.Count);
        Assert.Equal("001.01", missing.Version);
        Assert.Equal("Missing", missing.State);
        Assert.Null(missing.Filepath);
        Assert.NotNull(missing.InstalledOn);
    }
}
