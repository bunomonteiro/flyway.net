namespace Flyway.net.Execution.Local;

/// <summary>Runs Flyway from a local installation, starting Java directly.</summary>
public sealed class LocalFlywayExecutor : IFlywayExecutor
{
    private readonly FlywayInstallation _installation;
    private readonly IProcessRunner _processRunner;

    public LocalFlywayExecutor(FlywayInstallation installation, IProcessRunner? processRunner = null)
    {
        _installation = installation ?? throw new ArgumentNullException(nameof(installation));
        _processRunner = processRunner ?? new ProcessRunner();
    }

    /// <summary>
    /// Directory Flyway runs in, against which relative paths are resolved.
    /// Null keeps the current directory.
    /// </summary>
    public string? WorkingDirectory { get; init; }

    public async Task<FlywayExecutionResult> ExecuteAsync(FlywayExecutionRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        // Only the position is reported, as the value may be sensitive.
        for (var i = 0; i < request.Arguments.Count; i++)
        {
            if (!WindowsCodePage.CanRepresent(request.Arguments[i]))
            {
                var name = request.Arguments[i].Split('=')[0];
                throw new ArgumentException(
                    $"Argument '{name}' has characters outside the Windows code page, which Java would silently replace.",
                    nameof(request));
            }
        }

        var environment = request.EnvironmentVariables.ToDictionary(pair => pair.Key, pair => pair.Value);

        if (request.Password is not null)
        {
            environment[FlywayExecutionRequest.PasswordVariable] = request.Password;
        }

        return await _processRunner.RunAsync(
            new ProcessRequest(
                _installation.JavaExecutable,
                _installation.JavaArguments().Concat(request.Arguments).ToList(),
                environment,
                WorkingDirectory),
            cancellationToken).ConfigureAwait(false);
    }
}
