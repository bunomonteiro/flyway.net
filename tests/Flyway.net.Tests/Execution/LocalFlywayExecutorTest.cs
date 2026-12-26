using Flyway.net.Execution;
using Flyway.net.Execution.Local;

namespace Flyway.net.Tests.Execution;

public sealed class LocalFlywayExecutorTest : IDisposable
{
    private readonly FakeInstallation _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task PasswordGoesInTheEnvironmentAndNotInTheArguments()
    {
        // Arrange
        var runner = new RecordingProcessRunner();
        var executor = new LocalFlywayExecutor(new FlywayInstallation(_folder.Path), runner)
        {
            WorkingDirectory = _folder.Path,
        };

        // Act
        await executor.ExecuteAsync(
            new FlywayExecutionRequest(new[] { "-user=me", "info" }) { Password = "s3cret" },
            TestContext.Current.CancellationToken);

        // Assert
        var request = Assert.IsType<ProcessRequest>(runner.Request);
        Assert.Equal("s3cret", request.EnvironmentVariables["FLYWAY_PASSWORD"]);
        Assert.DoesNotContain(request.Arguments, argument => argument.Contains("s3cret"));
        Assert.Equal(new[] { "-user=me", "info" }, request.Arguments.Skip(request.Arguments.Count - 2));
        Assert.Equal(_folder.Path, request.WorkingDirectory);
    }

    [Fact]
    public async Task VariablesOfTheExecutorAreAddedUnlessTheRequestSetsThem()
    {
        // Arrange
        var runner = new RecordingProcessRunner();
        var executor = new LocalFlywayExecutor(new FlywayInstallation(_folder.Path), runner)
        {
            EnvironmentVariables = new Dictionary<string, string?> { ["OWN"] = "executor", ["SHARED"] = "executor" },
        };
        var execution = new FlywayExecutionRequest(new[] { "info" })
        {
            EnvironmentVariables = new Dictionary<string, string?> { ["SHARED"] = "request" },
        };

        // Act
        await executor.ExecuteAsync(execution, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("executor", runner.Request!.EnvironmentVariables["OWN"]);
        Assert.Equal("request", runner.Request.EnvironmentVariables["SHARED"]);
    }

    // No Windows ANSI code page, other than UTF-8, holds all of these.
    private const string OutsideTheCodePage = "\u65e5\u03a9\u0e01\ud83d\ude00";

    [Fact]
    public async Task ArgumentOutsideTheWindowsCodePageIsRejected()
    {
        Assert.SkipUnless(Path.DirectorySeparatorChar == '\\', "Only Windows has this limit.");

        // Arrange
        var runner = new RecordingProcessRunner();
        var executor = new LocalFlywayExecutor(new FlywayInstallation(_folder.Path), runner);
        var request = new FlywayExecutionRequest(new[] { $"-placeholders.name={OutsideTheCodePage}" });

        // Act
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => executor.ExecuteAsync(request, TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("-placeholders.name", exception.Message);
        Assert.DoesNotContain(OutsideTheCodePage, exception.Message);
        Assert.Null(runner.Request);
    }

    [Fact]
    public async Task ArgumentOutsideAsciiIsAcceptedOutsideWindows()
    {
        Assert.SkipWhen(Path.DirectorySeparatorChar == '\\', "Windows has a code page limit.");

        // Arrange
        var runner = new RecordingProcessRunner();
        var executor = new LocalFlywayExecutor(new FlywayInstallation(_folder.Path), runner);
        var request = new FlywayExecutionRequest(new[] { $"-placeholders.name={OutsideTheCodePage}" });

        // Act
        await executor.ExecuteAsync(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(runner.Request);
    }
}
