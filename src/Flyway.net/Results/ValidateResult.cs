using System.Text.Json.Serialization;

namespace Flyway.net.Results;

/// <summary>A failed validation is a result, not an exception: check <see cref="ValidationSuccessful"/>.</summary>
public sealed record ValidateResult : FlywayResult
{
    public bool ValidationSuccessful { get; init; }

    public int ValidateCount { get; init; }

    public ValidationError? ErrorDetails { get; init; }

    public IReadOnlyList<InvalidMigration> InvalidMigrations { get; init; } = Array.Empty<InvalidMigration>();

    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? AllErrorMessages { get; init; }
}

public sealed record InvalidMigration
{
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Version { get; init; }

    public string Description { get; init; } = string.Empty;

    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Filepath { get; init; }

    public ValidationError? ErrorDetails { get; init; }
}

public sealed record ValidationError
{
    /// <summary>For example <c>CHECKSUM_MISMATCH</c>.</summary>
    public string? ErrorCode { get; init; }

    public string? ErrorMessage { get; init; }
}
