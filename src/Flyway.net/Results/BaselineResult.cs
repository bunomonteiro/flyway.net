namespace Flyway.net.Results;

public sealed record BaselineResult : FlywayResult
{
    public string? BaselineVersion { get; init; }

    public bool SuccessfullyBaselined { get; init; }
}
