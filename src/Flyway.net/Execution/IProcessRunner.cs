namespace Flyway.net.Execution;

/// <summary>Starts a process and collects what it writes.</summary>
public interface IProcessRunner
{
    /// <summary>Runs a process to its end. A non-zero exit code does not throw.</summary>
    Task<FlywayExecutionResult> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default);
}

/// <summary>A process to start.</summary>
/// <param name="FileName">Executable to start. No shell is involved.</param>
/// <param name="Arguments">One item per argument, without any quoting.</param>
/// <param name="EnvironmentVariables">Added to the inherited environment; a null value removes the variable.</param>
/// <param name="WorkingDirectory">Null keeps the current directory.</param>
public sealed record ProcessRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string, string?> EnvironmentVariables,
    string? WorkingDirectory);
