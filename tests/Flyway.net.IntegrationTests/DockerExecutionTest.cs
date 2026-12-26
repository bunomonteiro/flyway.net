using System.Diagnostics;
using System.Text;
using Flyway.net.Execution;
using Flyway.net.Execution.Docker;
using Flyway.net.IntegrationTests.Infrastructure;

namespace Flyway.net.IntegrationTests;

/// <summary>Runs the official image against the database, on the same Docker network.</summary>
[Collection(PostgresCollection.Name)]
public sealed class DockerExecutionTest : IDisposable
{
    private readonly PostgresFixture _postgres;

    // Space, comma and accents in the mounted path.
    private readonly DirectoryInfo _folder = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"migrações, docker {Guid.NewGuid():N}"));

    public DockerExecutionTest(PostgresFixture postgres) => _postgres = postgres;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string Migrations(string name) => Path.Combine(AppContext.BaseDirectory, "Migrations", name);

    public void Dispose() => _folder.Delete(recursive: true);

    private void AddFile(string name, string content) =>
        File.WriteAllText(Path.Combine(_folder.FullName, name), content, new UTF8Encoding(false));

    private DockerOptions Options(string sqlDirectory) =>
        new() { Network = _postgres.NetworkName, SqlDirectory = sqlDirectory };

    private static Task<FlywayExecutionResult> RunAsync(
        TestDatabase database,
        DockerOptions options,
        string command,
        IEnumerable<string>? extraArguments = null,
        IProcessRunner? processRunner = null,
        CancellationToken? cancellationToken = null)
    {
        var arguments = new List<string>
        {
            $"-url={database.NetworkJdbcUrl}",
            $"-user={database.User}",
            "-outputType=json",
        };
        arguments.AddRange(extraArguments ?? []);
        arguments.Add(command);

        return new DockerFlywayExecutor(options, processRunner).ExecuteAsync(
            new FlywayExecutionRequest(arguments) { Password = database.Password },
            cancellationToken ?? Token);
    }

    [Fact]
    public async Task MigratesWithTheSqlDirectory()
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);

        // Act
        var result = await RunAsync(database, Options(Migrations("basic")), "migrate");

        // Assert
        Assert.True(result.ExitCode == 0, result.StandardOutput + result.StandardError);
        var json = result.Json();
        Assert.Equal(2, json.GetProperty("migrationsExecuted").GetInt32());
        Assert.StartsWith("/flyway/sql/", json.GetProperty("migrations")[0].GetProperty("filepath").GetString());
    }

    [Fact]
    public async Task FlywayFailureKeepsTheExitCodeAndOutput()
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);

        // Act
        var result = await RunAsync(database, Options(Migrations("broken")), "migrate");

        // Assert
        Assert.Equal(1, result.ExitCode);
        Assert.Equal("FAILED_VERSIONED_MIGRATION", result.Json().GetProperty("error").GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task UsesTheConfigurationOfAProjectDirectory()
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        Directory.CreateDirectory(Path.Combine(_folder.FullName, "scripts"));
        AddFile("flyway.toml", "[flyway]\nlocations = [\"filesystem:scripts\"]\n");
        AddFile(Path.Combine("scripts", "V1__from_project.sql"), "SELECT 1;");
        var options = new DockerOptions { Network = _postgres.NetworkName, ProjectDirectory = _folder.FullName };

        // Act
        var result = await RunAsync(database, options, "migrate");

        // Assert
        Assert.True(result.ExitCode == 0, result.StandardOutput + result.StandardError);
        Assert.Equal(1, result.Json().GetProperty("migrationsExecuted").GetInt32());
    }

    [Fact]
    public async Task ArgumentsAndPasswordArriveUnchanged()
    {
        // Arrange
        // Includes what a local run on Windows cannot pass: the container has no code page limit.
        string[] values = ["a&b|c \"d\" 'e' %f% \\", "ação 日本 Ω 😀", "C:\\dir with space\\"];
        const string password = "p@ss \"w0rd\" & | ' ção 日本";
        var database = await _postgres.CreateDatabaseAsync(Token);
        var role = $"role_{database.Name}";
        await _postgres.QueryAsync(
            database,
            $"CREATE ROLE {role} LOGIN PASSWORD '{password.Replace("'", "''")}'; GRANT CREATE ON SCHEMA public TO {role}",
            Token);
        AddFile("V1__values.sql",
            "CREATE TABLE received (position integer, value text);\n" + string.Concat(
                values.Select((_, i) => $"INSERT INTO received VALUES ({i}, $v$#[p{i}]$v$);\n")));

        // Act
        var result = await RunAsync(
            database.WithCredentials(role, password),
            Options(_folder.FullName),
            "migrate",
            values.Select((value, i) => $"-placeholders.p{i}={value}")
                .Concat(["-placeholderPrefix=#[", "-placeholderSuffix=]"]));

        // Assert
        Assert.True(result.ExitCode == 0, result.StandardOutput + result.StandardError);
        var received = await _postgres.QueryAsync(
            database, "SELECT encode(convert_to(value, 'UTF8'), 'hex') FROM received ORDER BY position", Token);
        var expected = values.Select(
            value => BitConverter.ToString(Encoding.UTF8.GetBytes(value)).Replace("-", "").ToLowerInvariant());
        Assert.Equal(string.Join("\n", expected), received.Replace("\r", ""));
    }

    [Fact]
    public async Task UnknownNetworkIsADockerError()
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        var options = new DockerOptions { Network = $"missing-{Guid.NewGuid():N}" };

        // Act
        var exception = await Assert.ThrowsAsync<DockerExecutionException>(() => RunAsync(database, options, "info"));

        // Assert
        Assert.Equal(125, exception.ExitCode);
    }

    [Fact]
    public async Task CancellationLeavesNoContainer()
    {
        // Arrange
        var database = await _postgres.CreateDatabaseAsync(Token);
        AddFile("V1__slow.sql", "SELECT pg_sleep(120);");
        var runner = new RecordingRunner();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var migrate = RunAsync(
            database, Options(_folder.FullName), "migrate", processRunner: runner, cancellationToken: cancellation.Token);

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

        Assert.NotEqual(string.Empty, await ContainersAsync(runner.ContainerName!));

        // Act
        cancellation.Cancel();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => migrate);
        Assert.Equal(string.Empty, await ContainersAsync(runner.ContainerName!));
    }

    private static async Task<string> ContainersAsync(string name)
    {
        var result = await new ProcessRunner().RunAsync(
            new ProcessRequest(
                "docker",
                ["ps", "--all", "--quiet", "--filter", $"name={name}"],
                new Dictionary<string, string?>(),
                null),
            Token);

        Assert.Equal(0, result.ExitCode);
        return result.StandardOutput.Trim();
    }

    private sealed class RecordingRunner : IProcessRunner
    {
        private readonly ProcessRunner _runner = new();

        public string? ContainerName { get; private set; }

        public Task<FlywayExecutionResult> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default)
        {
            if (request.Arguments[0] == "run")
            {
                ContainerName = request.Arguments[3];
            }

            return _runner.RunAsync(request, cancellationToken);
        }
    }
}
