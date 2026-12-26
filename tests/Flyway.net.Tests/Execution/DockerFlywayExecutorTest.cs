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
        // Act
        await RunAsync();

        // Assert
        var arguments = _runner.Request!.Arguments;
        Assert.Equal("docker", _runner.Request.FileName);
        Assert.Equal(new[] { "run", "--rm", "--name" }, arguments.Take(3));
        Assert.StartsWith("flyway-net-", arguments[3]);
        Assert.Equal(new[] { "redgate/flyway:13.15.0-alpine", "info" }, arguments.Skip(4));
    }

    [Fact]
    public async Task VariablesOfTheOptionsReachTheContainerUnlessTheRequestSetsThem()
    {
        // Arrange
        var options = new DockerOptions
        {
            EnvironmentVariables = new Dictionary<string, string?> { ["DB_PASSWORD"] = "secret", ["SHARED"] = "options" },
        };
        var execution = new FlywayExecutionRequest(new[] { "info" })
        {
            EnvironmentVariables = new Dictionary<string, string?> { ["SHARED"] = "request" },
        };

        // Act
        await RunAsync(options, execution);

        // Assert
        var request = _runner.Request!;
        Assert.Equal("secret", request.EnvironmentVariables["DB_PASSWORD"]);
        Assert.Equal("request", request.EnvironmentVariables["SHARED"]);
        Assert.Contains("DB_PASSWORD", request.Arguments);
        Assert.DoesNotContain(request.Arguments, argument => argument.Contains("secret"));
    }

    [Fact]
    public async Task SecretsAreForwardedByNameOnly()
    {
        // Arrange
        var execution = new FlywayExecutionRequest(new[] { "info" })
        {
            Password = "s3cret",
            EnvironmentVariables = new Dictionary<string, string?> { ["TOKEN"] = "t0ken", ["REMOVED"] = null },
        };

        // Act
        await RunAsync(request: execution);

        // Assert
        var request = _runner.Request!;
        Assert.DoesNotContain(request.Arguments, a => a.Contains("s3cret") || a.Contains("t0ken") || a == "REMOVED");
        Assert.Contains("FLYWAY_PASSWORD", request.Arguments);
        Assert.Contains("TOKEN", request.Arguments);
        Assert.Equal("s3cret", request.EnvironmentVariables["FLYWAY_PASSWORD"]);
    }

    [Fact]
    public async Task OptionsBecomeDockerArguments()
    {
        // Arrange
        var options = new DockerOptions
        {
            Image = "my/flyway:1",
            Network = "net",
            ExtraHosts = new[] { "host.docker.internal:host-gateway" },
            User = "1000:1000",
            SqlDirectory = _folder,
            ProjectDirectory = _folder,
            Volumes = new[] { new DockerVolume(_folder, "/data", ReadOnly: false) },
        };

        // Act
        await RunAsync(options);

        // Assert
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
        // Arrange
        var options = new DockerOptions { SqlDirectory = Path.Combine(_folder, "missing") };

        // Act & Assert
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
        // Arrange
        _runner.Answer = _ => new FlywayExecutionResult(exitCode, string.Empty, error);

        // Act
        var exception = await Assert.ThrowsAsync<DockerExecutionException>(() => RunAsync());

        // Assert
        Assert.Equal(exitCode, exception.ExitCode);
        Assert.Equal(error, exception.StandardError);
    }

    [Theory]
    [InlineData(1, "", "ERROR: Unable to obtain connection from database")]
    [InlineData(35, "{}", "")]
    public async Task FlywayFailuresAreReturned(int exitCode, string output, string error)
    {
        // Arrange
        _runner.Answer = _ => new FlywayExecutionResult(exitCode, output, error);

        // Act
        var result = await RunAsync();

        // Assert
        Assert.Equal(exitCode, result.ExitCode);
    }

    [Fact]
    public async Task CancellationRemovesTheContainer()
    {
        // Arrange
        _runner.Answer = request => request.Arguments[0] == "run"
            ? throw new OperationCanceledException()
            : new FlywayExecutionResult(0, request.Arguments[2] + "\n", string.Empty);

        // Act
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync());

        // Assert
        var name = _runner.Requests[0].Arguments[3];
        Assert.Equal(2, _runner.Requests.Count);
        Assert.Equal(new[] { "rm", "--force", name }, _runner.Requests[1].Arguments);
    }
}
