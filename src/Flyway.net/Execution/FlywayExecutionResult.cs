namespace Flyway.net.Execution;

/// <summary>Raw outcome of a Flyway run. An exit code of zero does not by itself mean success.</summary>
public sealed record FlywayExecutionResult(int ExitCode, string StandardOutput, string StandardError);
