namespace Flyway.net.Execution;

/// <summary>Runs Flyway somewhere: a local installation, a container and so on.</summary>
public interface IFlywayExecutor
{
    /// <summary>Runs Flyway and returns what it wrote. A non-zero exit code does not throw.</summary>
    Task<FlywayExecutionResult> ExecuteAsync(FlywayExecutionRequest request, CancellationToken cancellationToken = default);
}
