using Clarity.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Xunit;

namespace Clarity.Api.IntegrationTests;

/// <summary>
/// Starts a real postgres:16 container per test class, applies the EF Core migrations, and
/// hands out a fresh <see cref="ClarityDbContext"/> per call — so integration tests run against
/// the actual schema (indexes, constraints, JSONB columns) rather than an in-memory provider.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;

    public async Task InitializeAsync()
    {
        _container = new PostgreSqlBuilder("postgres:16")
            .WithDatabase("clarity")
            .WithUsername("clarity")
            .WithPassword("changeme")
            .Build();

        await _container.StartAsync();

        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    public string ConnectionString =>
        _container?.GetConnectionString() ?? throw new InvalidOperationException($"{nameof(PostgresFixture)} has not been initialized.");

    public ClarityDbContext CreateDbContext()
    {
        if (_container is null)
        {
            throw new InvalidOperationException($"{nameof(PostgresFixture)} has not been initialized.");
        }

        var optionsBuilder = new DbContextOptionsBuilder<ClarityDbContext>()
            .UseClarityDefaults(_container.GetConnectionString());
        return new ClarityDbContext(optionsBuilder.Options);
    }
}
