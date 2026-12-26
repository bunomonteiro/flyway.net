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
        var runner = new RecordingProcessRunner();
        var executor = new LocalFlywayExecutor(new FlywayInstallation(_folder.Path), runner)
        {
            WorkingDirectory = _folder.Path,
        };

        await executor.ExecuteAsync(
            new FlywayExecutionRequest(new[] { "-user=me", "info" }) { Password = "s3cret" },
            TestContext.Current.CancellationToken);

        var request = Assert.IsType<ProcessRequest>(runner.Request);
        Assert.Equal("s3cret", request.EnvironmentVariables["FLYWAY_PASSWORD"]);
        Assert.DoesNotContain(request.Arguments, argument => argument.Contains("s3cret"));
        Assert.Equal(new[] { "-user=me", "info" }, request.Arguments.Skip(request.Arguments.Count - 2));
        Assert.Equal(_folder.Path, request.WorkingDirectory);
    }

    [Fact]
    public async Task ArgumentOutsideTheWindowsCodePageIsRejected()
    {
        // No Windows ANSI code page, other than UTF-8, holds all of these.
        const string value = "\u65e5\u03a9\u0e01\ud83d\ude00";
        var runner = new RecordingProcessRunner();
        var executor = new LocalFlywayExecutor(new FlywayInstallation(_folder.Path), runner);
        var request = new FlywayExecutionRequest(new[] { $"-placeholders.name={value}" });

        if (Path.DirectorySeparatorChar != '\\')
        {
            await executor.ExecuteAsync(request, TestContext.Current.CancellationToken);
            Assert.NotNull(runner.Request);
            return;
        }

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => executor.ExecuteAsync(request, TestContext.Current.CancellationToken));

        Assert.Contains("-placeholders.name", exception.Message);
        Assert.DoesNotContain(value, exception.Message);
        Assert.Null(runner.Request);
    }

    private sealed class RecordingProcessRunner : IProcessRunner
    {
        public ProcessRequest? Request { get; private set; }

        public Task<FlywayExecutionResult> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default)
        {
            Request = request;
            return Task.FromResult(new FlywayExecutionResult(0, string.Empty, string.Empty));
        }
    }
}
