using System.Diagnostics;
using System.Text;
using Flyway.net.Execution;
using Flyway.net.Execution.Local;
using Flyway.net.IntegrationTests.Infrastructure;

namespace Flyway.net.IntegrationTests;

/// <summary>Checks, against the real Java process, what reaches Flyway and what comes back.</summary>
[Collection(PostgresCollection.Name)]
public sealed class LocalExecutionTest : IDisposable
{
    private static readonly string[] AwkwardValues =
    [
        "two words",
        "a&b|c<d>e^f",
        "%PATH% !x!",
        "say \"hi\"",
        "\"quoted\"",
        "it's",
        "trailing\\",
        "C:\\dir with space\\",
        "\\\"mixed\\\\\"",
        "* ?",
        "*:pending",
        "$1 (x); a=b @file",
        "line1\nline2",
        "", // not last, because QueryAsync trims the output
        "ação ü",
    ];

    private readonly PostgresFixture _postgres;

    // Space, ampersand and accents in the path of the migrations.
    private readonly DirectoryInfo _migrations = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"migrações & testes {Guid.NewGuid():N}"));

    public LocalExecutionTest(PostgresFixture postgres) => _postgres = postgres;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _migrations.Delete(recursive: true);

    private void AddMigration(string name, string sql) =>
        File.WriteAllText(Path.Combine(_migrations.FullName, name), sql, new UTF8Encoding(false));

    [Fact]
    public async Task ArgumentsArriveUnchanged()
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        var sql = new StringBuilder("CREATE TABLE received (position integer, value text);\n");

        // Another prefix: next to the dollar quotes, the default one would read as an escaped "$${".
        for (var i = 0; i < AwkwardValues.Length; i++)
        {
            sql.Append($"INSERT INTO received VALUES ({i}, $v$#[p{i}]$v$);\n");
        }

        AddMigration("V1__values.sql", sql.ToString());

        // Act
        var result = await FlywayCli.RunAsync(
            database,
            "migrate",
            _migrations.FullName,
            AwkwardValues.Select((value, i) => $"-placeholders.p{i}={value}")
                .Concat(["-placeholderPrefix=#[", "-placeholderSuffix=]"]),
            processRunner: null,
            Token);

        // Assert
        Assert.True(result.ExitCode == 0, result.StandardOutput + result.StandardError);

        // Hexadecimal, so that the comparison does not depend on how psql output is decoded.
        var received = await _postgres.QueryAsync(
            database,
            "SELECT encode(convert_to(value, 'UTF8'), 'hex') FROM received ORDER BY position",
            Token);
        var expected = AwkwardValues.Select(
            value => BitConverter.ToString(Encoding.UTF8.GetBytes(value)).Replace("-", "").ToLowerInvariant());

        Assert.Equal(string.Join("\n", expected), received.Replace("\r", ""));
    }

    [Fact]
    public async Task OutputIsReadAsUtf8()
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        AddMigration("V1__criação.sql", "SELECT 1;");

        // Act
        var result = await FlywayCli.RunAsync(database, "info", _migrations.FullName, [], processRunner: null, Token);

        // Assert
        var migration = result.Json().GetProperty("migrations")[0];
        Assert.Equal("criação", migration.GetProperty("description").GetString());
        Assert.Contains(_migrations.Name, migration.GetProperty("filepath").GetString());
    }

    [Fact]
    public async Task TextOutsideAsciiArrivesWithoutALocale()
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        AddMigration("V1__value.sql", "CREATE TABLE received AS SELECT '${value}' AS value;");
        var environment = FlywayCli.IsolatedEnvironment();
        environment["LANG"] = environment["LC_ALL"] = environment["LC_CTYPE"] = null;
        var executor = new LocalFlywayExecutor(new FlywayInstallation(FlywayHome.Locate()));

        // Act
        var result = await executor.ExecuteAsync(
            new FlywayExecutionRequest(
            [
                $"-url={database.JdbcUrl}",
                $"-user={database.User}",
                $"-locations=filesystem:{_migrations.FullName}",
                "-placeholders.value=ação ü",
                "migrate",
            ])
            {
                Password = database.Password,
                EnvironmentVariables = environment,
            },
            Token);

        // Assert
        Assert.True(result.ExitCode == 0, result.StandardOutput + result.StandardError);
        Assert.Equal("t", await _postgres.QueryAsync(database, "SELECT encode(convert_to(value, 'UTF8'), 'hex') = '61c3a7c3a36f20c3bc' FROM received", Token));
    }

    [Fact]
    public async Task PasswordWithSpecialCharactersConnects()
    {
        // Arrange
        const string password = "p@ss \"w0rd\" & | ' %x% ção 日本Ω";
        var database = await _postgres.CreateDatabaseAsync(Token);
        var role = $"role_{database.Name}";
        await _postgres.QueryAsync(
            database, $"CREATE ROLE {role} LOGIN PASSWORD '{password.Replace("'", "''")}'", Token);

        // Act
        var result = await FlywayCli.RunAsync(
            database.WithCredentials(role, password), "info", "basic", Token);

        // Assert
        Assert.True(result.ExitCode == 0, result.StandardOutput + result.StandardError);
    }

    [Fact]
    public async Task CancellationStopsJava()
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        AddMigration("V1__slow.sql", "SELECT pg_sleep(120);");
        var processId = 0;
        var runner = new ProcessRunner { Started = id => processId = id };
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var migrate = FlywayCli.RunAsync(database, "migrate", _migrations.FullName, [], runner, cancellation.Token);

        await WaitForSleepingMigrationAsync(database, migrate);

        // Act
        var stopwatch = Stopwatch.StartNew();
        cancellation.Cancel();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => migrate);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(30), $"Took {stopwatch.Elapsed}.");
        Assert.NotEqual(0, processId);
        Assert.False(IsRunning(processId), "Java is still running.");
    }

    private async Task WaitForSleepingMigrationAsync(TestDatabase database, Task migrate)
    {
        var timeout = Stopwatch.StartNew();

        while (await _postgres.QueryAsync(
            database,
            "SELECT count(*) FROM pg_stat_activity WHERE wait_event = 'PgSleep' AND datname = current_database()",
            Token) == "0")
        {
            Assert.False(migrate.IsCompleted, "Flyway finished before reaching the slow migration.");
            Assert.True(timeout.Elapsed < TimeSpan.FromMinutes(1), "The slow migration never started.");
            await Task.Delay(200, Token);
        }
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
