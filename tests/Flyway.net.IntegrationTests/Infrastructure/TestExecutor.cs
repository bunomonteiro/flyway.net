using Flyway.net.Execution;
using Flyway.net.Execution.Docker;
using Flyway.net.Execution.Local;

namespace Flyway.net.IntegrationTests.Infrastructure;

/// <summary>The executor of a test that runs both locally and in Docker.</summary>
public static class TestExecutor
{
    /// <param name="postgres">Gives the network of the database to the container.</param>
    /// <param name="folder">Working directory of a local run, and the SQL directory of the container.</param>
    /// <param name="docker">Where to run.</param>
    /// <param name="variables">Environment variables Flyway receives.</param>
    public static IFlywayExecutor Create(
        PostgresFixture postgres, TestFolder folder, bool docker, params (string Name, string Value)[] variables)
    {
        var environment = docker ? new Dictionary<string, string?>() : FlywayCli.IsolatedEnvironment();

        foreach (var (name, value) in variables)
        {
            environment[name] = value;
        }

        return docker
            ? new DockerFlywayExecutor(new DockerOptions
            {
                Network = postgres.NetworkName,
                SqlDirectory = folder.FullName,
                EnvironmentVariables = environment,
            })
            : new LocalFlywayExecutor(new FlywayInstallation(FlywayHome.Locate()))
            {
                WorkingDirectory = folder.FullName,
                EnvironmentVariables = environment,
            };
    }
}
