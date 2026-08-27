using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Clarity.Api.HealthChecks;

/// <summary>
/// A lightweight presence check, not a real API call — confirms the Riot and Anthropic API keys are
/// configured at all, never their validity. Reports only which key names are missing, never their
/// values (see Phase 18's secrets audit — a health check response is as much an accidental-secret-
/// leak surface as a log line or an error response).
/// </summary>
public sealed class ApiKeysHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(configuration["RIOT_API_KEY"]))
        {
            missing.Add("RIOT_API_KEY");
        }

        if (string.IsNullOrWhiteSpace(configuration["ANTHROPIC_API_KEY"]))
        {
            missing.Add("ANTHROPIC_API_KEY");
        }

        var result = missing.Count == 0
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy($"Missing configuration keys: {string.Join(", ", missing)}");

        return Task.FromResult(result);
    }
}
