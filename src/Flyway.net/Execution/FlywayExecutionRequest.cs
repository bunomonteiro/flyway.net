namespace Flyway.net.Execution;

/// <summary>What to run: the Flyway arguments, the password and extra environment variables.</summary>
public sealed class FlywayExecutionRequest
{
    /// <summary>Environment variable that carries the password.</summary>
    public const string PasswordVariable = "FLYWAY_PASSWORD";

    /// <summary>Creates a request.</summary>
    /// <param name="arguments">Command line arguments, ending with the command.</param>
    /// <exception cref="ArgumentException">The password is among the arguments.</exception>
    public FlywayExecutionRequest(IEnumerable<string> arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }

        Arguments = arguments.ToList().AsReadOnly();

        if (Arguments.Any(IsPassword))
        {
            throw new ArgumentException(
                $"Do not pass the password as an argument, it would show in the process list. Use {nameof(Password)}.",
                nameof(arguments));
        }
    }

    /// <summary>Command line arguments, one per item and without any quoting.</summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>Sent to Flyway in the <c>FLYWAY_PASSWORD</c> environment variable.</summary>
    public string? Password { get; init; }

    /// <summary>Added to the environment inherited by Flyway. A null value removes the variable.</summary>
    public IReadOnlyDictionary<string, string?> EnvironmentVariables { get; init; } = new Dictionary<string, string?>();

    /// <summary>
    /// The variables of the executor, then <see cref="EnvironmentVariables"/> over them, then the password
    /// in the variable Flyway reads it from.
    /// </summary>
    internal Dictionary<string, string?> Environment(IReadOnlyDictionary<string, string?> executorVariables)
    {
        var environment = executorVariables.ToDictionary(pair => pair.Key, pair => pair.Value);

        foreach (var pair in EnvironmentVariables)
        {
            environment[pair.Key] = pair.Value;
        }

        if (Password is not null)
        {
            environment[PasswordVariable] = Password;
        }

        return environment;
    }

    private static bool IsPassword(string argument)
    {
        var separator = argument.IndexOf('=');

        if (separator < 0)
        {
            return false;
        }

        var key = argument.Substring(0, separator);

        return key.Equals("-password", StringComparison.OrdinalIgnoreCase)
            || (key.StartsWith("-environments.", StringComparison.OrdinalIgnoreCase)
                && key.EndsWith(".password", StringComparison.OrdinalIgnoreCase));
    }
}
