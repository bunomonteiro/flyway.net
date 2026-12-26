namespace Flyway.net.Results;

/// <summary>Flyway failed, or answered something that could not be understood.</summary>
public sealed class FlywayException : Exception
{
    private const int RedgateEditionRequired = 35;

    /// <summary>Creates the exception of a failed command.</summary>
    public FlywayException(
        string message,
        int exitCode,
        string standardOutput,
        string standardError,
        FlywayError? error = null,
        FlywayResult? partialResult = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ExitCode = exitCode;
        StandardOutput = standardOutput;
        StandardError = standardError;
        Error = error;
        PartialResult = partialResult;
    }

    /// <summary>Exit code of Flyway.</summary>
    public int ExitCode { get; }

    /// <summary>The password of the request is masked.</summary>
    public string StandardOutput { get; }

    /// <summary>The password of the request is masked.</summary>
    public string StandardError { get; }

    /// <summary>What Flyway reported before failing, as <see cref="FlywayResult.Log"/>.</summary>
    public IReadOnlyList<FlywayLogEntry> Log { get; init; } = Array.Empty<FlywayLogEntry>();

    /// <summary>Null when Flyway did not report one, as when its output is not JSON.</summary>
    public FlywayError? Error { get; }

    /// <see cref="FlywayError.ErrorCode"/> of <see cref="Error"/>.
    public string? ErrorCode => Error?.ErrorCode;

    /// <see cref="FlywayError.SqlState"/> of <see cref="Error"/>.
    public string? SqlState => Error?.SqlState;

    /// <summary>The command or option is only available in the paid editions.</summary>
    public bool RequiresRedgateEdition => ExitCode == RedgateEditionRequired;

    /// <summary>What the command had done, when it reports it: a failed <c>migrate</c> gives a <see cref="MigrateResult"/>.</summary>
    public FlywayResult? PartialResult { get; }
}
