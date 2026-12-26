using System.Runtime.InteropServices;

namespace Flyway.net.IntegrationTests.Infrastructure;

/// <summary>Finds the Flyway command line used by the tests.</summary>
public static class FlywayHome
{
    public const string EnvironmentVariable = "FLYWAY_HOME";
    private const string DefaultFolder = "flyway-13.15.0";

    public static string ScriptName =>
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "flyway.cmd" : "flyway";

    public static string Locate()
    {
        var configured = Environment.GetEnvironmentVariable(EnvironmentVariable);
        var path = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(RepositoryRoot(), DefaultFolder)
            : Path.GetFullPath(configured);

        if (!File.Exists(Path.Combine(path, ScriptName)))
        {
            throw new InvalidOperationException(
                $"Flyway command line not found: there is no '{ScriptName}' in '{path}'. " +
                $"Set {EnvironmentVariable} to the installation folder, or extract it to '{DefaultFolder}' in the repository root.");
        }

        return path;
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Flyway.net.sln")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException($"Repository root not found. Set {EnvironmentVariable}.");
    }
}
