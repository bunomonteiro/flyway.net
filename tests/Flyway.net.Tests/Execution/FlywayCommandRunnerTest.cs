using Flyway.net.Execution;
using Flyway.net.Results;

namespace Flyway.net.Tests.Execution;

public class FlywayCommandRunnerTest
{
    [Fact]
    public async Task AsksForJsonOnceAndPutsTheCommandLast()
    {
        // Arrange
        var executor = new RecordingExecutor();

        // Act
        await new FlywayCommandRunner(executor).RunAsync<TestConnectionResult>(
            "testConnection",
            new[] { "-url=x", "-OUTPUTTYPE=text", "-outputLogsInJson=false" },
            "s3cret",
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new[] { "-url=x", "-outputType=json", "-outputLogsInJson=true", "testConnection" }, executor.Request!.Arguments);
        Assert.Equal("s3cret", executor.Request.Password);
    }

    private sealed class RecordingExecutor : IFlywayExecutor
    {
        public FlywayExecutionRequest? Request { get; private set; }

        public Task<FlywayExecutionResult> ExecuteAsync(FlywayExecutionRequest request, CancellationToken cancellationToken = default)
        {
            Request = request;
            return Task.FromResult(new FlywayExecutionResult(0, "{\"successfulConnections\": []}", string.Empty));
        }
    }
}
