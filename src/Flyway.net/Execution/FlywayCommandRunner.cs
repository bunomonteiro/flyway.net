using Flyway.net.Results;

namespace Flyway.net.Execution;

/// <summary>Runs one command asking for JSON, and reads the answer.</summary>
internal sealed class FlywayCommandRunner
{
    private const string OutputType = "-outputType=";

    private readonly IFlywayExecutor _executor;

    public FlywayCommandRunner(IFlywayExecutor executor) =>
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));

    public async Task<T> RunAsync<T>(
        string command,
        IEnumerable<string> arguments,
        string? password = null,
        IReadOnlyDictionary<string, string?>? environmentVariables = null,
        CancellationToken cancellationToken = default)
        where T : FlywayResult
    {
        // Flyway fails when a parameter is repeated, so any output type of the caller is dropped.
        var all = arguments
            .Where(argument => !argument.StartsWith(OutputType, StringComparison.OrdinalIgnoreCase))
            .Concat(new[] { OutputType + "json", command });

        var request = new FlywayExecutionRequest(all)
        {
            Password = password,
            EnvironmentVariables = environmentVariables ?? new Dictionary<string, string?>(),
        };

        var execution = await _executor.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

        return FlywayOutputParser.Parse<T>(execution, password);
    }
}
