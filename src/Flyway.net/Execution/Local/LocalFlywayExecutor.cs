using System.Runtime.InteropServices;

namespace Flyway.net.Execution.Local;

/// <summary>
/// Runs Flyway from a local installation, starting Java directly. On Linux without a locale, Java is given
/// <c>C.UTF-8</c>, so that text outside ASCII reaches Flyway as it is.
/// </summary>
public sealed class LocalFlywayExecutor : IFlywayExecutor
{
    private readonly FlywayInstallation _installation;
    private readonly IProcessRunner _processRunner;

    /// <summary>Creates the executor.</summary>
    /// <param name="installation">Flyway to run.</param>
    /// <param name="processRunner">Null starts real processes.</param>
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

    /// <summary>
    /// Added to the environment Flyway inherits from this process. A null value removes the variable, and
    /// what a request sets takes precedence. Those that choose how Java starts, such as <c>JAVA_ARGS</c>,
    /// are only read from this process.
    /// </summary>
    public IReadOnlyDictionary<string, string?> EnvironmentVariables { get; init; } = new Dictionary<string, string?>();

    /// <inheritdoc />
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

        var environment = request.Environment(EnvironmentVariables);

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            var variable = FlywayInstallation.LocaleVariableToSet(
                name => environment.TryGetValue(name, out var value) ? value : _installation.Variable(name));

            if (variable is not null)
            {
                environment[variable] = "C.UTF-8";
            }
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
