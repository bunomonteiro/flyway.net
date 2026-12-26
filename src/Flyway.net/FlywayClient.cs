using Flyway.net.Execution;
using Flyway.net.Results;

namespace Flyway.net;

/// <summary>
/// The Flyway commands. Where Flyway runs is up to the executor. A command that fails throws a
/// <see cref="FlywayException"/>.
/// </summary>
public sealed class FlywayClient
{
    private readonly FlywayCommandRunner _runner;

    /// <summary>Creates a client that runs Flyway through <paramref name="executor"/>.</summary>
    public FlywayClient(IFlywayExecutor executor) => _runner = new FlywayCommandRunner(executor);

    /// <summary>The details and state of every migration.</summary>
    public Task<InfoResult> InfoAsync(FlywaySettings? settings = null, CancellationToken cancellationToken = default) =>
        RunAsync<InfoResult>("info", settings, cancellationToken);

    /// <summary>Migrates the schema, creating the schema history table if needed.</summary>
    public Task<MigrateResult> MigrateAsync(FlywaySettings? settings = null, CancellationToken cancellationToken = default) =>
        RunAsync<MigrateResult>("migrate", settings, cancellationToken);

    /// <summary>
    /// Validates the applied migrations against the available ones. A failed validation does not throw:
    /// check <see cref="ValidateResult.ValidationSuccessful"/>.
    /// </summary>
    public Task<ValidateResult> ValidateAsync(FlywaySettings? settings = null, CancellationToken cancellationToken = default) =>
        RunAsync<ValidateResult>("validate", settings, cancellationToken);

    /// <summary>Repairs the schema history table.</summary>
    public Task<RepairResult> RepairAsync(FlywaySettings? settings = null, CancellationToken cancellationToken = default) =>
        RunAsync<RepairResult>("repair", settings, cancellationToken);

    /// <summary>Baselines an existing database at <see cref="FlywaySettings.BaselineVersion"/>.</summary>
    public Task<BaselineResult> BaselineAsync(FlywaySettings? settings = null, CancellationToken cancellationToken = default) =>
        RunAsync<BaselineResult>("baseline", settings, cancellationToken);

    /// <summary>
    /// Drops all objects in the configured schemas. Refused unless <see cref="FlywaySettings.CleanDisabled"/> is false.
    /// </summary>
    public Task<CleanResult> CleanAsync(FlywaySettings? settings = null, CancellationToken cancellationToken = default) =>
        RunAsync<CleanResult>("clean", settings, cancellationToken);

    /// <summary>Checks that the database can be reached with the settings.</summary>
    public Task<TestConnectionResult> TestConnectionAsync(FlywaySettings? settings = null, CancellationToken cancellationToken = default) =>
        RunAsync<TestConnectionResult>("testConnection", settings, cancellationToken);

    /// <summary>Version and edition of Flyway. Needs no database.</summary>
    public Task<VersionResult> VersionAsync(CancellationToken cancellationToken = default) =>
        RunAsync<VersionResult>("version", null, cancellationToken);

    /// <summary>The databases this Flyway supports. Needs no database.</summary>
    public Task<ListEnginesResult> ListEnginesAsync(CancellationToken cancellationToken = default) =>
        RunAsync<ListEnginesResult>("list-engines", null, cancellationToken);

    private Task<T> RunAsync<T>(string command, FlywaySettings? settings, CancellationToken cancellationToken)
        where T : FlywayResult =>
        _runner.RunAsync<T>(
            command,
            settings?.ToArguments() ?? Array.Empty<string>(),
            settings?.Password,
            cancellationToken: cancellationToken);
}
