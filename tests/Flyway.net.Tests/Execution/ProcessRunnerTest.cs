using System.Diagnostics;
using System.Runtime.InteropServices;
using Flyway.net.Execution;

namespace Flyway.net.Tests.Execution;

public class ProcessRunnerTest
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A process that ends at once, leaving a child that holds its output for some 15 seconds.</summary>
    private static ProcessRequest LeavesAChildBehind() => RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
        ? new ProcessRequest("cmd", ["/c", "start", "/b", "ping", "-n", "15", "127.0.0.1"], new Dictionary<string, string?>(), null)
        : new ProcessRequest("/bin/sh", ["-c", "sleep 15 &"], new Dictionary<string, string?>(), null);

    [Fact]
    public async Task CancellationWorksWhileAChildHoldsTheOutput()
    {
        // Arrange
        var processId = 0;
        var runner = new ProcessRunner { Started = id => processId = id };
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = runner.RunAsync(LeavesAChildBehind(), cancellation.Token);
        var timeout = Stopwatch.StartNew();

        while (IsRunning(processId))
        {
            Assert.True(timeout.Elapsed < TimeSpan.FromSeconds(10), "The process did not end.");
            await Task.Delay(50, Token);
        }

        // Time for the runner to notice the end and start waiting for the output.
        await Task.Delay(1000, Token);
        Assert.False(run.IsCompleted, "The child is not holding the output.");

        // Act
        cancellation.Cancel();
        var finished = await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(5), Token));

        // Assert
        Assert.True(finished == run, "The cancellation was ignored.");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
    }

    [Fact]
    public async Task CancellationWorksWhenPartOfTheTreeCannotBeEnded()
    {
        // Arrange
        var runner = new ProcessRunner
        {
            // What Kill does when a descendant cannot be ended: the others are, and then it throws.
            Terminate = process =>
            {
                process.Kill();
                throw new AggregateException("Access is denied.");
            },
        };
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var run = runner.RunAsync(RunsForAWhile(), cancellation.Token);

        // Act
        var thrown = Record.Exception(cancellation.Cancel);

        // Assert
        Assert.Null(thrown);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
    }

    private static ProcessRequest RunsForAWhile() => RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
        ? new ProcessRequest("ping", ["-n", "15", "127.0.0.1"], new Dictionary<string, string?>(), null)
        : new ProcessRequest("/bin/sleep", ["15"], new Dictionary<string, string?>(), null);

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
