namespace Flyway.net.Execution.Docker;

/// <summary>Docker could not run the container, so Flyway never got to answer.</summary>
public sealed class DockerExecutionException : InvalidOperationException
{
    /// <summary>Creates the exception from the answer of <c>docker</c>.</summary>
    public DockerExecutionException(int exitCode, string standardError)
        : base($"Docker could not run Flyway (exit code {exitCode}): {standardError.Trim()}")
    {
        ExitCode = exitCode;
        StandardError = standardError;
    }

    /// <summary>Exit code of <c>docker</c>.</summary>
    public int ExitCode { get; }

    /// <summary>What <c>docker</c> wrote about the failure.</summary>
    public string StandardError { get; }
}
