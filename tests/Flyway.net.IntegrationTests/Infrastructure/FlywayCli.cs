using System.Text.Json;
using Flyway.net.Execution;
using Flyway.net.Execution.Local;

namespace Flyway.net.IntegrationTests.Infrastructure;

/// <summary>Runs the local CLI through the library, isolated from the configuration of the machine.</summary>
public static class FlywayCli
{
    public static Task<FlywayExecutionResult> RunAsync(
        TestDatabase database,
        string command,
        string migrations,
        CancellationToken cancellationToken,
        params string[] extraArguments) =>
        RunAsync(
            database,
            command,
            Path.Combine(AppContext.BaseDirectory, "Migrations", migrations),
            extraArguments,
            processRunner: null,
            cancellationToken);

    public static async Task<FlywayExecutionResult> RunAsync(
        TestDatabase database,
        string command,
        string migrationsFolder,
        IEnumerable<string> extraArguments,
        IProcessRunner? processRunner,
        CancellationToken cancellationToken)
    {
        // Explicit values override the conf/flyway.toml that the installation always loads.
        var arguments = new List<string>
        {
            $"-url={database.JdbcUrl}",
            $"-user={database.User}",
            $"-locations=filesystem:{migrationsFolder}",
            "-outputType=json",
        };
        arguments.AddRange(extraArguments);
        arguments.Add(command);

        var workingDirectory = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), $"flyway-net-{Guid.NewGuid():N}"));

        try
        {
            var executor = new LocalFlywayExecutor(new FlywayInstallation(FlywayHome.Locate()), processRunner)
            {
                WorkingDirectory = workingDirectory.FullName,
            };

            return await executor.ExecuteAsync(
                new FlywayExecutionRequest(arguments)
                {
                    Password = database.Password,
                    EnvironmentVariables = IsolatedEnvironment(),
                },
                cancellationToken);
        }
        finally
        {
            workingDirectory.Delete(recursive: true);
        }
    }

    /// <summary>Keeps the FLYWAY_* variables of the machine out of the tests.</summary>
    public static Dictionary<string, string?> IsolatedEnvironment() =>
        Environment.GetEnvironmentVariables().Keys
            .Cast<string>()
            .Where(name => name.StartsWith("FLYWAY_", StringComparison.OrdinalIgnoreCase) && name != "FLYWAY_JAVA_CMD")
            .ToDictionary(name => name, _ => (string?)null);

    public static JsonElement Json(this FlywayExecutionResult result)
    {
        try
        {
            using var document = JsonDocument.Parse(result.StandardOutput);
            return document.RootElement.Clone();
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(
                $"Flyway did not return JSON (exit code {result.ExitCode}).\nstdout: {result.StandardOutput}\nstderr: {result.StandardError}",
                exception);
        }
    }
}
