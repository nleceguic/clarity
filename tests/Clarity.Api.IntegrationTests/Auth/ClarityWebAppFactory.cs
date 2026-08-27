using Microsoft.AspNetCore.Mvc.Testing;

namespace Clarity.Api.IntegrationTests.Auth;

/// <summary>
/// Boots the real ASP.NET Core host (unlike every other test in this project, which instantiates
/// controllers directly — see the Phase 5 plan's "Design decision" note) against a real, already-
/// migrated Postgres container, so [Authorize]/JwtBearer validation/per-player rate limiting — none
/// of which run for a directly-instantiated controller — are genuinely exercised end-to-end.
/// Sets its config as process environment variables in the constructor (not <c>ConfigureWebHost</c>)
/// for the same documented reason <see cref="OpenApi.ClarityApiFactory"/> does: <c>Program.cs</c>
/// reads this configuration inline, before <c>WebApplicationFactory</c>'s config-override hook can
/// run. Every test using this factory must belong to <see cref="PostgresCollection"/> so these
/// process-wide environment variable writes never race another <c>WebApplicationFactory</c> instance.
/// </summary>
public sealed class ClarityWebAppFactory : WebApplicationFactory<Program>
{
    /// <summary>Fixed so tests can hand-sign their own tokens (e.g. an already-expired one) that the real middleware still validates as correctly signed. &gt;=32 bytes, satisfying HS256's minimum key size.</summary>
    public const string TestJwtSigningKey = "integration-test-signing-key-please-do-not-use-in-real-deployments";

    public ClarityWebAppFactory(string connectionString)
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", connectionString);
        Environment.SetEnvironmentVariable("RIOT_API_KEY", "integration-test-riot-key");
        Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", "integration-test-anthropic-key");
        Environment.SetEnvironmentVariable("JWT_SIGNING_KEY", TestJwtSigningKey);
    }
}
