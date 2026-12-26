using System.Text.Json.Serialization;

namespace Flyway.net.Results;

/// <summary>A failed validation is a result, not an exception: check <see cref="ValidationSuccessful"/>.</summary>
public sealed record ValidateResult : FlywayResult
{
    /// <summary>Whether the applied migrations match the available ones.</summary>
    public bool ValidationSuccessful { get; init; }

    /// <summary>How many migrations were validated.</summary>
    public int ValidateCount { get; init; }

    /// <summary>Why the validation failed; null when it did not.</summary>
    public ValidationError? ErrorDetails { get; init; }

    /// <summary>The migrations that did not pass.</summary>
    public IReadOnlyList<InvalidMigration> InvalidMigrations { get; init; } = Array.Empty<InvalidMigration>();

    /// <summary>All the failures in one text.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? AllErrorMessages { get; init; }
}

/// <summary>A migration that did not pass validation.</summary>
public sealed record InvalidMigration
{
    /// <summary>Null for repeatable migrations.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Version { get; init; }

    /// <summary>Description taken from the file name.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Script, as Flyway sees it.</summary>
    [JsonConverter(typeof(EmptyAsNullConverter))]
    public string? Filepath { get; init; }

    /// <summary>What is wrong with it.</summary>
    public ValidationError? ErrorDetails { get; init; }
}

/// <summary>A validation failure.</summary>
public sealed record ValidationError
{
    /// <summary>For example <c>CHECKSUM_MISMATCH</c>.</summary>
    public string? ErrorCode { get; init; }

    /// <summary>Explanation from Flyway.</summary>
    public string? ErrorMessage { get; init; }
}
