namespace Flyway.net.Results;

/// <summary>Result of <c>baseline</c>.</summary>
public sealed record BaselineResult : FlywayResult
{
    /// <summary>Version recorded.</summary>
    public string? BaselineVersion { get; init; }

    /// <summary>Whether the baseline was recorded.</summary>
    public bool SuccessfullyBaselined { get; init; }
}
