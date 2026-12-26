using Flyway.net.Execution;
using Flyway.net.Execution.Docker;

namespace Flyway.net.Tests.Execution;

public sealed class DockerFlywayExecutorTest : IDisposable
{
    private readonly RecordingProcessRunner _runner = new();
    private readonly string _folder = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"flyway docker {Guid.NewGuid():N}")).FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private Task<FlywayExecutionResult> RunAsync(DockerOptions? options = null, FlywayExecutionRequest? request = null) =>
        new DockerFlywayExecutor(options, _runner)
            .ExecuteAsync(request ?? new FlywayExecutionRequest(new[] { "info" }), Token);

    [Fact]
    public async Task RunsTheDefaultImageAndRemovesTheContainer()
    {
        await RunAsync();

        var arguments = _runner.Request!.Arguments;
        Assert.Equal("docker", _runner.Request.FileName);
        Assert.Equal(new[] { "run", "--rm", "--name" }, arguments.Take(3));
        Assert.StartsWith("flyway-net-", arguments[3]);
        Assert.Equal(new[] { "redgate/flyway:13.15.0-alpine", "info" }, arguments.Skip(4));
    }

    [Fact]
    public async Task SecretsAreForwardedByNameOnly()
    {
        await RunAsync(request: new FlywayExecutionRequest(new[] { "info" })
        {
            Password = "s3cret",
            EnvironmentVariables = new Dictionary<string, string?> { ["TOKEN"] = "t0ken", ["REMOVED"] = null },
        });

        var request = _runner.Request!;
        Assert.DoesNotContain(request.Arguments, a => a.Contains("s3cret") || a.Contains("t0ken") || a == "REMOVED");
        Assert.Contains("FLYWAY_PASSWORD", request.Arguments);
        Assert.Contains("TOKEN", request.Arguments);
        Assert.Equal("s3cret", request.EnvironmentVariables["FLYWAY_PASSWORD"]);
    }

    [Fact]
    public async Task OptionsBecomeDockerArguments()
    {
        await RunAsync(new DockerOptions
        {
            Image = "my/flyway:1",
            Network = "net",
            ExtraHosts = new[] { "host.docker.internal:host-gateway" },
            User = "1000:1000",
            SqlDirectory = _folder,
            ProjectDirectory = _folder,
            Volumes = new[] { new DockerVolume(_folder, "/data", ReadOnly: false) },
        });

        var line = string.Join(" ", _runner.Request!.Arguments);
        Assert.Contains("--network net", line);
        Assert.Contains("--add-host host.docker.internal:host-gateway", line);
        Assert.Contains("--user 1000:1000", line);
        Assert.Contains($"type=bind,source={_folder},target=/flyway/sql,readonly", line);
        Assert.Contains($"type=bind,source={_folder},target=/flyway/project --mount", line);
        Assert.Contains($"type=bind,source={_folder},target=/data my/flyway:1", line);
        Assert.EndsWith("my/flyway:1 -workingDirectory=/flyway/project info", line);
    }

    [Fact]
    public async Task MissingDirectoryIsNotSilentlyCreated()
    {
        var options = new DockerOptions { SqlDirectory = Path.Combine(_folder, "missing") };

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => RunAsync(options));
        Assert.Empty(_runner.Requests);
    }

    [Theory]
    [InlineData(125, "docker: Error response from daemon: network x not found")]
    [InlineData(127, "exec failed")]
    [InlineData(1, "error during connect: Get \"http://host/_ping\": refused")]
    [InlineData(1, "Cannot connect to the Docker daemon at unix:///var/run/docker.sock.")]
    public async Task DockerFailuresThrow(int exitCode, string error)
    {
        _runner.Answer = _ => new FlywayExecutionResult(exitCode, string.Empty, error);

        var exception = await Assert.ThrowsAsync<DockerExecutionException>(() => RunAsync());

        Assert.Equal(exitCode, exception.ExitCode);
        Assert.Equal(error, exception.StandardError);
    }

    [Theory]
    [InlineData(1, "", "ERROR: Unable to obtain connection from database")]
    [InlineData(35, "{}", "")]
    public async Task FlywayFailuresAreReturned(int exitCode, string output, string error)
    {
        _runner.Answer = _ => new FlywayExecutionResult(exitCode, output, error);

        var result = await RunAsync();

        Assert.Equal(exitCode, result.ExitCode);
    }

    [Fact]
    public async Task CancellationRemovesTheContainer()
    {
        _runner.Answer = request => request.Arguments[0] == "run"
            ? throw new OperationCanceledException()
            : new FlywayExecutionResult(0, request.Arguments[2] + "\n", string.Empty);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync());

        var name = _runner.Requests[0].Arguments[3];
        Assert.Equal(2, _runner.Requests.Count);
        Assert.Equal(new[] { "rm", "--force", name }, _runner.Requests[1].Arguments);
    }
}
