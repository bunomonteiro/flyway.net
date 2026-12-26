namespace Flyway.net.Results;

/// <summary>The <c>error</c> object Flyway writes when a command fails.</summary>
public sealed record FlywayError
{
    /// <summary>For example <c>DB_CONNECTION</c>, <c>VALIDATE_ERROR</c> or just <c>ERROR</c>.</summary>
    public string? ErrorCode { get; init; }

    /// <summary>More specific code, when there is one.</summary>
    public string? SubErrorCode { get; init; }

    /// <summary>Explanation from Flyway.</summary>
    public string? Message { get; init; }

    /// <summary>SQLSTATE of the database error.</summary>
    public string? SqlState { get; init; }

    /// <summary>Vendor code of the database error.</summary>
    public int? SqlErrorCode { get; init; }

    /// <summary>Line of the script that failed.</summary>
    public int? LineNumber { get; init; }

    /// <summary>Script that failed, as Flyway sees it: in Docker, a path inside the container.</summary>
    public string? Path { get; init; }
}
