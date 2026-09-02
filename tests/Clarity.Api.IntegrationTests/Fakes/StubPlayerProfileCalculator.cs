using Clarity.Api.Services;
using Clarity.ChampionAdvisor.Models;

namespace Clarity.Api.IntegrationTests.Fakes;

/// <summary>Hand-written test double (no mocking framework, per this repo's convention) — returns a canned result without touching the database or the performance/style profile engines.</summary>
public sealed class StubPlayerProfileCalculator(bool result = true) : IPlayerProfileCalculator
{
    public List<Guid> RecomputedPlayerIds { get; } = [];

    public Task<bool> RecomputeAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        RecomputedPlayerIds.Add(playerId);
        return Task.FromResult(result);
    }

    public Task<(PerformanceProfileResult Performance, StyleProfileResult Style)?> ComputeProfilesAsync(
        Guid playerId, CancellationToken cancellationToken = default) =>
        Task.FromResult<(PerformanceProfileResult, StyleProfileResult)?>(null);
}
