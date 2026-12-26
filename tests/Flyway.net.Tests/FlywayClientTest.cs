using Flyway.net.Execution;

namespace Flyway.net.Tests;

public class FlywayClientTest
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SendsTheSettingsAndTheCommand()
    {
        var executor = new RecordingExecutor("{\"operation\": \"migrate\", \"success\": true}");

        var result = await new FlywayClient(executor).MigrateAsync(
            new FlywaySettings { User = "me", Password = "s3cret" }, Token);

        Assert.True(result.Success);
        Assert.Equal(new[] { "-user=me", "-outputType=json", "-outputLogsInJson=true", "migrate" }, executor.Request!.Arguments);
        Assert.Equal("s3cret", executor.Request.Password);
    }

    [Fact]
    public async Task ReadsVersionAndEngines()
    {
        var version = await new FlywayClient(new RecordingExecutor(Fixture("version"))).VersionAsync(Token);
        var engines = await new FlywayClient(new RecordingExecutor(Fixture("list-engines"))).ListEnginesAsync(Token);

        Assert.Equal("13.15.0", version.FlywayVersion);
        Assert.Null(version.Edition);
        Assert.Contains(version.PluginVersions, plugin => plugin.Name == "DuckDB" && plugin.IsLicensed);
        Assert.Equal("13.15.0", engines.FlywayVersion);
        Assert.Contains(engines.Engines, engine => engine.Name == "PostgreSQL");
    }

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".json"));

    private sealed class RecordingExecutor(string output) : IFlywayExecutor
    {
        public FlywayExecutionRequest? Request { get; private set; }

        public Task<FlywayExecutionResult> ExecuteAsync(FlywayExecutionRequest request, CancellationToken cancellationToken = default)
        {
            Request = request;
            return Task.FromResult(new FlywayExecutionResult(0, output, string.Empty));
        }
    }
}
