namespace Flyway.net.Execution.Docker;

/// <summary>
/// Runs Flyway in a container through the <c>docker</c> command line. Unlike a local run, the container
/// only receives the environment variables of the request. While it runs, anyone allowed to inspect
/// containers can read them, the password included.
/// </summary>
public sealed class DockerFlywayExecutor : IFlywayExecutor
{
    private const string ProjectPath = "/flyway/project";

    private static readonly string[] DaemonErrors =
    {
        "error during connect",
        "cannot connect to the docker daemon",
        "failed to connect to the docker api",
        "permission denied while trying to connect",
    };

    private readonly DockerOptions _options;
    private readonly IProcessRunner _processRunner;

    /// <summary>Creates the executor.</summary>
    /// <param name="options">Null uses the defaults.</param>
    /// <param name="processRunner">Null starts real processes.</param>
    public DockerFlywayExecutor(DockerOptions? options = null, IProcessRunner? processRunner = null)
    {
        _options = options ?? new DockerOptions();
        _processRunner = processRunner ?? new ProcessRunner();
    }

    /// <inheritdoc />
    public async Task<FlywayExecutionResult> ExecuteAsync(FlywayExecutionRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var container = $"flyway-net-{Guid.NewGuid():N}";
        var environment = request.EnvironmentVariables
            .Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        if (request.Password is not null)
        {
            environment[FlywayExecutionRequest.PasswordVariable] = request.Password;
        }

        var run = new ProcessRequest(
            _options.DockerCommand,
            RunArguments(container, environment.Keys, request.Arguments),
            environment,
            WorkingDirectory: null);

        FlywayExecutionResult result;

        try
        {
            result = await _processRunner.RunAsync(run, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Killing the docker client does not stop the container.
            await RemoveAsync(container).ConfigureAwait(false);
            throw;
        }

        if (IsDockerError(result))
        {
            throw new DockerExecutionException(result.ExitCode, result.StandardError);
        }

        return result;
    }

    private List<string> RunArguments(string container, IEnumerable<string> variables, IReadOnlyList<string> flywayArguments)
    {
        var arguments = new List<string> { "run", "--rm", "--name", container };

        if (_options.Network is not null)
        {
            arguments.AddRange(new[] { "--network", _options.Network });
        }

        foreach (var host in _options.ExtraHosts)
        {
            arguments.AddRange(new[] { "--add-host", host });
        }

        if (_options.User is not null)
        {
            arguments.AddRange(new[] { "--user", _options.User });
        }

        foreach (var volume in Volumes())
        {
            arguments.Add("--mount");
            arguments.Add(Mount(volume));
        }

        // Name only: docker takes the value from its own environment, keeping it out of the process list.
        foreach (var variable in variables)
        {
            arguments.AddRange(new[] { "-e", variable });
        }

        arguments.Add(_options.Image);

        if (_options.ProjectDirectory is not null)
        {
            arguments.Add("-workingDirectory=" + ProjectPath);
        }

        arguments.AddRange(flywayArguments);

        return arguments;
    }

    private IEnumerable<DockerVolume> Volumes()
    {
        var folders = new (string? Source, string Target, bool ReadOnly)[]
        {
            (_options.SqlDirectory, "/flyway/sql", true),
            (_options.ConfDirectory, "/flyway/conf", true),
            (_options.DriversDirectory, "/flyway/drivers", true),
            (_options.JarsDirectory, "/flyway/jars", true),
            (_options.ProjectDirectory, ProjectPath, false),
        };

        return folders
            .Where(folder => folder.Source is not null)
            .Select(folder => new DockerVolume(folder.Source!, folder.Target, folder.ReadOnly))
            .Concat(_options.Volumes);
    }

    private static string Mount(DockerVolume volume)
    {
        var source = Path.GetFullPath(volume.Source);

        if (!Directory.Exists(source) && !File.Exists(source))
        {
            throw new DirectoryNotFoundException($"Cannot mount '{source}' on '{volume.Target}': it does not exist.");
        }

        var mount = $"type=bind,{Field("source", source)},{Field("target", volume.Target)}";

        return volume.ReadOnly ? mount + ",readonly" : mount;
    }

    // --mount is read as CSV, so a comma or a quote requires the whole field to be quoted.
    private static string Field(string key, string value)
    {
        var field = $"{key}={value}";

        return field.IndexOfAny(new[] { ',', '"' }) < 0 ? field : $"\"{field.Replace("\"", "\"\"")}\"";
    }

    private static bool IsDockerError(FlywayExecutionResult result)
    {
        // 125 to 127 are reserved by "docker run"; an unreachable daemon exits with 1, like Flyway.
        if (result.ExitCode is >= 125 and <= 127)
        {
            return true;
        }

        return result.ExitCode != 0
            && string.IsNullOrWhiteSpace(result.StandardOutput)
            && DaemonErrors.Any(message => result.StandardError.IndexOf(message, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private async Task RemoveAsync(string container)
    {
        var remove = new ProcessRequest(
            _options.DockerCommand,
            new[] { "rm", "--force", container },
            new Dictionary<string, string?>(),
            WorkingDirectory: null);

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

            // The daemon may still be creating the container when the client is killed, hence the retries.
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                var result = await _processRunner.RunAsync(remove, timeout.Token).ConfigureAwait(false);

                if (result.ExitCode == 0 && result.StandardOutput.Contains(container))
                {
                    return;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(500), timeout.Token).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            // Best effort: the cancellation is what the caller has to see.
        }
    }
}
