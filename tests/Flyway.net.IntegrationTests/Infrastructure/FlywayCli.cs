using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Flyway.net.IntegrationTests.Infrastructure;

/// <summary>
/// Minimal test harness that calls the official launch script.
/// The library's own local executor replaces it in phase 2 of docs/PLANO-2.0.md.
/// Arguments are only quoted, so it is meant for the controlled values used by these tests.
/// </summary>
public static class FlywayCli
{
    public static async Task<FlywayCliResult> RunAsync(
        TestDatabase database,
        string command,
        string migrations,
        CancellationToken cancellationToken,
        params string[] extraArguments)
    {
        var locations = Path.Combine(AppContext.BaseDirectory, "Migrations", migrations);

        // Explicit values override the conf/flyway.toml that the installation always loads.
        var arguments = new List<string>
        {
            $"-url={database.JdbcUrl}",
            $"-user={database.User}",
            $"-locations=filesystem:{locations}",
            "-outputType=json",
        };
        arguments.AddRange(extraArguments);
        arguments.Add(command);

        var workingDirectory = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), $"flyway-net-{Guid.NewGuid():N}"));

        try
        {
            return await ExecuteAsync(arguments, database.Password, workingDirectory.FullName, cancellationToken);
        }
        finally
        {
            workingDirectory.Delete(recursive: true);
        }
    }

    private static async Task<FlywayCliResult> ExecuteAsync(
        IEnumerable<string> arguments,
        string password,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var script = Path.Combine(FlywayHome.Locate(), FlywayHome.ScriptName);
        var joined = string.Join(" ", arguments.Select(Quote));
        var windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        var startInfo = new ProcessStartInfo
        {
            FileName = windows ? "cmd.exe" : script,
            Arguments = windows ? $"/d /s /c \"{Quote(script)} {joined}\"" : joined,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        // Keep FLYWAY_* variables of the machine out of the tests.
        var inherited = startInfo.Environment.Keys
            .Where(key => key.StartsWith("FLYWAY_", StringComparison.OrdinalIgnoreCase))
            .ToList();
        inherited.ForEach(key => startInfo.Environment.Remove(key));
        startInfo.Environment["FLYWAY_PASSWORD"] = password;

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        var finished = Task.Run(process.WaitForExit);

        if (await Task.WhenAny(finished, Task.Delay(TimeSpan.FromMinutes(2), cancellationToken)) != finished)
        {
            process.Kill();
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("Flyway did not finish in two minutes.");
        }

        return new FlywayCliResult(process.ExitCode, await output, await error);
    }

    private static string Quote(string value) => $"\"{value}\"";
}

public sealed record FlywayCliResult(int ExitCode, string Output, string Error)
{
    public JsonElement Json()
    {
        try
        {
            using var document = JsonDocument.Parse(Output);
            return document.RootElement.Clone();
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(
                $"Flyway did not return JSON (exit code {ExitCode}).\nstdout: {Output}\nstderr: {Error}", exception);
        }
    }
}
