using Microsoft.AspNetCore.Mvc.Testing;

namespace Clarity.Api.IntegrationTests.OpenApi;

/// <summary>
/// Boots the real ASP.NET Core host in-memory purely to generate its OpenAPI document — no
/// Postgres/Testcontainers involved (unlike every other test in this project). <c>Program.cs</c>
/// reads <c>RIOT_API_KEY</c>/<c>ANTHROPIC_API_KEY</c>/<c>JWT_SIGNING_KEY</c>/<c>ConnectionStrings:Default</c> inline via top-level statements before
/// <c>WebApplicationFactory</c>'s <c>ConfigureWebHost</c> config-override hook has a chance to run
/// (a known ordering quirk for minimal-hosting <c>Program.cs</c> entry points), so this factory
/// instead sets them as process environment variables in its static constructor — picked up by
/// <c>WebApplicationBuilder</c>'s default environment-variable configuration source before
/// <c>Program.cs</c>'s own guards run. Harmless placeholder values: OpenAPI generation never
/// connects to Postgres or calls the Riot API.
/// </summary>
public sealed class ClarityApiFactory : WebApplicationFactory<Program>
{
    static ClarityApiFactory()
    {
        Environment.SetEnvironmentVariable("RIOT_API_KEY", "openapi-snapshot-test-key");
        Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", "openapi-snapshot-test-key");
        Environment.SetEnvironmentVariable("JWT_SIGNING_KEY", "openapi-snapshot-test-signing-key-at-least-32-bytes-long");
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", "Host=localhost;Port=5432;Database=clarity;Username=clarity;Password=unused");
    }
}
