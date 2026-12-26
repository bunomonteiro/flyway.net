namespace Flyway.net.Execution.Docker;

/// <summary>Docker could not run the container, so Flyway never got to answer.</summary>
public sealed class DockerExecutionException : InvalidOperationException
{
    public DockerExecutionException(int exitCode, string standardError)
        : base($"Docker could not run Flyway (exit code {exitCode}): {standardError.Trim()}")
    {
        ExitCode = exitCode;
        StandardError = standardError;
    }

    public int ExitCode { get; }

    public string StandardError { get; }
}
