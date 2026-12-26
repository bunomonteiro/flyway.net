using System.Diagnostics;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Networks;
using Testcontainers.PostgreSql;

namespace Flyway.net.IntegrationTests.Infrastructure;

/// <summary>One PostgreSQL container for the whole collection; each test asks for its own database.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string Username = "flyway";
    private const string Password = "flyway-test-password";

    private const string NetworkAlias = "postgres";

    private readonly INetwork _network = new NetworkBuilder().Build();
    private readonly PostgreSqlContainer _container;

    public PostgresFixture() => _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithUsername(Username)
        .WithPassword(Password)
        .WithNetwork(_network)
        .WithNetworkAliases(NetworkAlias)
        .Build();

    /// <summary>Network where other containers reach the database through <see cref="TestDatabase.NetworkJdbcUrl"/>.</summary>
    public string NetworkName => _network.Name;

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync()
    {
        await _container.DisposeAsync();
        await _network.DisposeAsync();
    }

    public async Task<TestDatabase> CreateDatabaseAsync(CancellationToken cancellationToken)
    {
        var name = $"test_{Guid.NewGuid():N}";
        var result = await _container.ExecScriptAsync($"CREATE DATABASE {name};", cancellationToken);

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"Could not create database {name}: {result.Stderr}");
        }

        var url = $"jdbc:postgresql://{_container.Hostname}:{_container.GetMappedPublicPort(PostgreSqlBuilder.PostgreSqlPort)}/{name}";
        var networkUrl = $"jdbc:postgresql://{NetworkAlias}:{PostgreSqlBuilder.PostgreSqlPort}/{name}";
        return new TestDatabase(name, url, networkUrl, Username, Password);
    }

    /// <summary>Runs SQL with psql inside the container and returns its unaligned, tuples only output.</summary>
    public async Task<string> QueryAsync(TestDatabase database, string sql, CancellationToken cancellationToken)
    {
        var result = await _container.ExecAsync(
            ["psql", "-U", Username, "-d", database.Name, "-At", "-v", "ON_ERROR_STOP=1", "-c", sql],
            cancellationToken);

        return result.ExitCode == 0
            ? result.Stdout.Trim()
            : throw new InvalidOperationException($"Query failed: {result.Stderr}");
    }

    /// <summary>Waits until a migration of the run is sleeping in the database, so that it can be cancelled.</summary>
    public async Task WaitForSleepingMigrationAsync(TestDatabase database, Task migrate, CancellationToken cancellationToken)
    {
        var timeout = Stopwatch.StartNew();

        while (await QueryAsync(
            database,
            "SELECT count(*) FROM pg_stat_activity WHERE wait_event = 'PgSleep' AND datname = current_database()",
            cancellationToken) == "0")
        {
            Assert.False(migrate.IsCompleted, "Flyway finished before reaching the slow migration.");
            Assert.True(timeout.Elapsed < TimeSpan.FromMinutes(1), "The slow migration never started.");
            await Task.Delay(200, cancellationToken);
        }
    }
}

// Not a record: on net48 the init accessor polyfill is ambiguous in this project.
public sealed class TestDatabase(string name, string jdbcUrl, string networkJdbcUrl, string user, string password)
{
    public string Name { get; } = name;
    public string JdbcUrl { get; } = jdbcUrl;
    public string NetworkJdbcUrl { get; } = networkJdbcUrl;
    public string User { get; } = user;
    public string Password { get; } = password;

    public TestDatabase WithCredentials(string newUser, string newPassword) => new(Name, JdbcUrl, NetworkJdbcUrl, newUser, newPassword);
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "PostgreSQL";
}
