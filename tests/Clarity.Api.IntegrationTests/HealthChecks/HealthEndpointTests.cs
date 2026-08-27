using System.Net;
using Clarity.Api.IntegrationTests.Auth;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using Xunit;

namespace Clarity.Api.IntegrationTests.HealthChecks;

/// <summary>
/// Every test here that needs a "healthy" Redis uses a dedicated <see cref="RedisContainer"/> (this
/// class's own, not the shared <see cref="PostgresFixture"/>'s Postgres) — Redis:ConnectionString is
/// set as a process environment variable immediately before constructing each factory, the same
/// documented workaround <see cref="ClarityWebAppFactory"/> itself uses for Program.cs's inline
/// config reads. Safe because this class is in <see cref="PostgresCollection"/>, guaranteeing
/// sequential execution against every other WebApplicationFactory-based test in this project.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class HealthEndpointTests(PostgresFixture fixture) : IAsyncLifetime
{
    private RedisContainer _redisContainer = null!;

    public async Task InitializeAsync()
    {
        _redisContainer = new RedisBuilder("redis:7").Build();
        await _redisContainer.StartAsync();
    }

    public async Task DisposeAsync() => await _redisContainer.DisposeAsync();

    [Fact]
    public async Task Health_ReturnsOk_EvenWhenDatabaseIsUnreachable()
    {
        Environment.SetEnvironmentVariable("Redis__ConnectionString", _redisContainer.GetConnectionString());
        // An address nothing listens on — Npgsql will fail to connect, proving /health's
        // Predicate = _ => false truly never evaluates any check, not just "usually fast".
        using var client = new ClarityWebAppFactory("Host=127.0.0.1;Port=1;Database=nope;Username=nope;Password=nope;Timeout=1").CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task HealthReady_ReturnsOk_WhenPostgresAndRedisAndApiKeysAreAllHealthy()
    {
        Environment.SetEnvironmentVariable("Redis__ConnectionString", _redisContainer.GetConnectionString());
        using var client = new ClarityWebAppFactory(fixture.ConnectionString).CreateClient();

        var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task HealthReady_ReturnsServiceUnavailable_WhenRedisIsUnreachable()
    {
        Environment.SetEnvironmentVariable("Redis__ConnectionString", "127.0.0.1:1");
        using var client = new ClarityWebAppFactory(fixture.ConnectionString).CreateClient();

        var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    /// <summary>
    /// The literal "stopping the container mid-test" scenario — a dedicated Postgres container this
    /// test alone owns, never the shared <see cref="PostgresFixture"/> every other test in this
    /// project depends on.
    /// </summary>
    [Fact]
    public async Task HealthReady_ReturnsServiceUnavailable_WhenPostgresGoesDownMidTest()
    {
        Environment.SetEnvironmentVariable("Redis__ConnectionString", _redisContainer.GetConnectionString());
        await using var dedicatedPostgres = new PostgreSqlBuilder("postgres:16")
            .WithDatabase("clarity")
            .WithUsername("clarity")
            .WithPassword("changeme")
            .Build();
        await dedicatedPostgres.StartAsync();

        using var client = new ClarityWebAppFactory(dedicatedPostgres.GetConnectionString()).CreateClient();

        var healthyResponse = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, healthyResponse.StatusCode);

        await dedicatedPostgres.StopAsync();

        var degradedResponse = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, degradedResponse.StatusCode);
    }
}
