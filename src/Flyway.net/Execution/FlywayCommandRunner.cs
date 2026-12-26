using Flyway.net.Results;

namespace Flyway.net.Execution;

/// <summary>Runs one command asking for JSON, result and log, and reads the answer.</summary>
internal sealed class FlywayCommandRunner
{
    private const string OutputType = "-outputType=";
    private const string LogsInJson = "-outputLogsInJson=";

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
        // Flyway fails when a parameter is repeated, so these are dropped if the caller sends them.
        // The result goes to stdout and the log, which would otherwise be lost, to stderr.
        var all = arguments
            .Where(argument => !argument.StartsWith(OutputType, StringComparison.OrdinalIgnoreCase)
                && !argument.StartsWith(LogsInJson, StringComparison.OrdinalIgnoreCase))
            .Concat(new[] { OutputType + "json", LogsInJson + "true", command });

        var request = new FlywayExecutionRequest(all)
        {
            Password = password,
            EnvironmentVariables = environmentVariables ?? new Dictionary<string, string?>(),
        };

        var execution = await _executor.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);

        return FlywayOutputParser.Parse<T>(execution, password);
    }
}
