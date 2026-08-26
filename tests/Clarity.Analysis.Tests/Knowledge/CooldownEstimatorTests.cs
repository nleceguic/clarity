using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Knowledge.Models;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Tests.Knowledge;

public sealed class CooldownEstimatorTests
{
    [Fact]
    public void EstimateState_NoLastCastTimestamp_ReturnsUnknown()
    {
        // The always-true case for an enemy — Timeline-V5 exposes no cast event for anyone.
        var result = CooldownEstimator.EstimateState(SummonerSpell.Flash, cdrPercent: 0, lastCastTimestamp: null, queryTimestamp: 1_000_000);

        Assert.Equal(KnowledgeState.Unknown, result.State);
        Assert.Null(result.SecondsUntilReady);
    }

    [Fact]
    public void EstimateState_ElapsedTimeExceedsBaseCooldown_ReturnsInferredReady()
    {
        // Flash base cooldown 300s; 301s have passed with no CDR.
        var result = CooldownEstimator.EstimateState(
            SummonerSpell.Flash, cdrPercent: 0, lastCastTimestamp: 0, queryTimestamp: 301_000);

        Assert.Equal(KnowledgeState.Inferred, result.State);
        Assert.Equal(0, result.SecondsUntilReady);
    }

    [Fact]
    public void EstimateState_ElapsedTimeBelowBaseCooldown_ReturnsInferredWithRemainingSeconds()
    {
        // Flash base cooldown 300s; only 100s have passed with no CDR → 200s remaining.
        var result = CooldownEstimator.EstimateState(
            SummonerSpell.Flash, cdrPercent: 0, lastCastTimestamp: 0, queryTimestamp: 100_000);

        Assert.Equal(KnowledgeState.Inferred, result.State);
        Assert.Equal(200, result.SecondsUntilReady);
    }

    [Fact]
    public void EstimateState_CooldownReductionShortensEffectiveCooldown()
    {
        // Smite base cooldown 90s; 20% CDR → effective 72s. 75s elapsed → ready.
        var result = CooldownEstimator.EstimateState(
            SummonerSpell.Smite, cdrPercent: 20, lastCastTimestamp: 0, queryTimestamp: 75_000);

        Assert.Equal(KnowledgeState.Inferred, result.State);
        Assert.Equal(0, result.SecondsUntilReady);
    }
}
