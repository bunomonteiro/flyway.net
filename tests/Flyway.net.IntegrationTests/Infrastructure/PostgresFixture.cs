using Testcontainers.PostgreSql;

namespace Flyway.net.IntegrationTests.Infrastructure;

/// <summary>One PostgreSQL container for the whole collection; each test asks for its own database.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string Username = "flyway";
    private const string Password = "flyway-test-password";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithUsername(Username)
        .WithPassword(Password)
        .Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    public async Task<TestDatabase> CreateDatabaseAsync(CancellationToken cancellationToken)
    {
        var name = $"test_{Guid.NewGuid():N}";
        var result = await _container.ExecScriptAsync($"CREATE DATABASE {name};", cancellationToken);

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"Could not create database {name}: {result.Stderr}");
        }

        var url = $"jdbc:postgresql://{_container.Hostname}:{_container.GetMappedPublicPort(PostgreSqlBuilder.PostgreSqlPort)}/{name}";
        return new TestDatabase(name, url, Username, Password);
    }
}

public sealed record TestDatabase(string Name, string JdbcUrl, string User, string Password);

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "PostgreSQL";
}
