using Clarity.Api.Services;

namespace Clarity.Api.IntegrationTests.Fakes;

/// <summary>Hand-written test double (no mocking framework, per this repo's convention) — returns a canned result without touching the database or the Champion Advisor engines.</summary>
public sealed class StubChampionRecommendationCalculator(bool result = true) : IChampionRecommendationCalculator
{
    public List<Guid> RecomputedPlayerIds { get; } = [];

    public Task<bool> RecomputeAsync(Guid playerId, string locale = "en", CancellationToken cancellationToken = default)
    {
        RecomputedPlayerIds.Add(playerId);
        return Task.FromResult(result);
    }
}
