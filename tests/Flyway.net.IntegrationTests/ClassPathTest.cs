using System.Text.RegularExpressions;
using Flyway.net.Execution;
using Flyway.net.Execution.Docker;
using Flyway.net.Execution.Local;
using Flyway.net.IntegrationTests.Infrastructure;

namespace Flyway.net.IntegrationTests;

/// <summary>A new version of Flyway may add folders to its launch scripts: this is what notices it.</summary>
public class ClassPathTest
{
    [Theory]
    [InlineData("flyway")]
    [InlineData("flyway.cmd")]
    public void CoversTheScriptOfTheLocalInstallation(string name)
    {
        // Arrange
        var script = Path.Combine(FlywayHome.Locate(), name);
        Assert.SkipUnless(File.Exists(script), $"This distribution has no '{name}' script.");

        // Act
        var content = File.ReadAllText(script);

        // Assert
        AssertCovers(content);
    }

    [Fact]
    public async Task CoversTheScriptOfTheDockerImage()
    {
        // Act
        var result = await new ProcessRunner().RunAsync(
            new ProcessRequest(
                "docker",
                ["run", "--rm", "--entrypoint", "cat", DockerOptions.DefaultImage, "/flyway/flyway"],
                new Dictionary<string, string?>(),
                null),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.ExitCode == 0, result.StandardError);
        AssertCovers(result.StandardOutput);
    }

    private static void AssertCovers(string script)
    {
        var folders = Regex.Matches(script, @"INSTALLDIR%?[\\/]((?:lib|drivers)(?:[\\/]\w+)*)[\\/]\*")
            .Cast<Match>()
            .Select(match => match.Groups[1].Value.Replace('\\', '/'))
            .ToList();

        Assert.Contains("lib/flyway", folders);
        Assert.Empty(folders.Except(FlywayInstallation.ClassPathFolders));
    }
}
