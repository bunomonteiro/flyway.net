namespace Flyway.net.Execution;

/// <summary>Runs Flyway somewhere: a local installation, a container and so on.</summary>
public interface IFlywayExecutor
{
    Task<FlywayExecutionResult> ExecuteAsync(FlywayExecutionRequest request, CancellationToken cancellationToken = default);
}
