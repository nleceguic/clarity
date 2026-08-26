using Clarity.ChampionAdvisor;
using Clarity.ChampionAdvisor.Models;
using Clarity.Domain.Entities;

namespace Clarity.ChampionAdvisor.Tests;

/// <summary>
/// End-to-end fixture: constructed player-profile inputs producing one recommendation in each of the
/// four Spec §18.2 buckets, run through the full Performance → Style → FitScore → Bucketer pipeline.
/// </summary>
public sealed class ChampionAdvisorFixtureTests
{
    private static PerformanceProfileResult Performance(decimal averageKda) => new()
    {
        GamesSampled = 20,
        WinRate = 0.55m,
        AverageKda = averageKda,
        AverageCsPerMinute = 5.0m,
        AverageGoldPerMinute = 350m,
        AverageXpPerMinute = 400m,
        KillParticipation = 0.5m,
        ObjectiveParticipation = 0.4m,
        PhaseBreakdown = new Dictionary<GamePhase, PhaseRates>
        {
            [GamePhase.Early] = new() { CsPerMinute = 4.5m, GoldPerMinute = 300m, XpPerMinute = 350m },
            [GamePhase.Mid] = new() { CsPerMinute = 5.0m, GoldPerMinute = 380m, XpPerMinute = 420m },
            [GamePhase.Late] = new() { CsPerMinute = 5.5m, GoldPerMinute = 420m, XpPerMinute = 460m },
        },
    };

    private static StyleProfileResult Style(decimal aggression, decimal riskTolerance, decimal farmingScalingLean, decimal decisionQuality, decimal skirmishParticipation) => new()
    {
        GamesSampled = 20,
        AggressionScore = aggression,
        FarmingScalingLean = farmingScalingLean,
        GankFrequencyPerGame = 1.2m,
        GankQualityScore = 0.7m,
        SkirmishTeamfightParticipationScore = skirmishParticipation,
        RiskTolerance = riskTolerance,
        DecisionQualityScore = decisionQuality,
    };

    private static ChampionCharacteristics Champion(
        string name, decimal snowball, decimal scaling, decimal mechanical, decimal macro, decimal skillshot, decimal combo, decimal teamDependency, decimal metaStrength) => new()
        {
            ChampionId = 999,
            ChampionName = name,
            PatchVersion = "14.1",
            MechanicalDifficulty = mechanical,
            MacroComplexity = macro,
            SkillshotDependency = skillshot,
            ComboComplexity = combo,
            TeamDependency = teamDependency,
            ScalingCurve = scaling,
            SnowballPotential = snowball,
            MetaStrength = metaStrength,
        };

    [Fact]
    public void BestFitExample_AggressiveHighSkillPlayerOnMatchingChampion_BucketsAsBestFit()
    {
        var performance = Performance(averageKda: 10m); // skill proxy saturates at 1.0
        var style = Style(aggression: 0.6m, riskTolerance: 0.6m, farmingScalingLean: 0.5m, decisionQuality: 1.0m, skirmishParticipation: 1.0m);
        var champion = Champion("Lee Sin", snowball: 0.6m, scaling: 0.5m, mechanical: 0.9m, macro: 0.9m, skillshot: 0.9m, combo: 0.9m, teamDependency: 0.8m, metaStrength: 0.6m);

        var fitScore = FitScoreEngine.Compute(performance, style, champion);
        var recommendation = RecommendationBucketer.Classify(fitScore, champion.ChampionName);

        Assert.Equal(ChampionFitBucket.BestFit, recommendation.Bucket);
        Assert.Equal(6, recommendation.Strengths.Count);
        Assert.Empty(recommendation.Improvements);
    }

    [Fact]
    public void PotentialExample_PartiallyMatchedPlayer_BucketsAsPotentialWithMixedExplanation()
    {
        var performance = Performance(averageKda: 0m);
        var style = Style(aggression: 0.5m, riskTolerance: 0.5m, farmingScalingLean: 0.5m, decisionQuality: 0m, skirmishParticipation: 0m);
        var champion = Champion("Vi", snowball: 0.6m, scaling: 0.4m, mechanical: 0.6m, macro: 0.6m, skillshot: 0.5m, combo: 0.5m, teamDependency: 0.5m, metaStrength: 0.5m);

        var fitScore = FitScoreEngine.Compute(performance, style, champion);
        var recommendation = RecommendationBucketer.Classify(fitScore, champion.ChampionName);

        Assert.Equal(ChampionFitBucket.Potential, recommendation.Bucket);
        Assert.Equal(["Aggression", "Scaling"], recommendation.Strengths.Select(f => f.Dimension));
        Assert.Equal(["Mechanical", "Macro"], recommendation.Improvements.Select(f => f.Dimension));
    }

    [Fact]
    public void ChallengeExample_MostlyMismatchedPlayer_BucketsAsChallengeWithMixedExplanation()
    {
        var performance = Performance(averageKda: 0m);
        var style = Style(aggression: 0.5m, riskTolerance: 0.5m, farmingScalingLean: 0.5m, decisionQuality: 0m, skirmishParticipation: 0m);
        var champion = Champion("Nidalee", snowball: 0.8m, scaling: 0.8m, mechanical: 0.8m, macro: 0.8m, skillshot: 0.7m, combo: 0.7m, teamDependency: 0.7m, metaStrength: 0.4m);

        var fitScore = FitScoreEngine.Compute(performance, style, champion);
        var recommendation = RecommendationBucketer.Classify(fitScore, champion.ChampionName);

        Assert.Equal(ChampionFitBucket.Challenge, recommendation.Bucket);
        Assert.Equal(["Aggression", "Scaling"], recommendation.Strengths.Select(f => f.Dimension));
        Assert.Equal(4, recommendation.Improvements.Count);
    }

    [Fact]
    public void AvoidExample_TotallyMismatchedPlayerOnHighMetaChampion_BucketsAsAvoid()
    {
        var performance = Performance(averageKda: 0m);
        var style = Style(aggression: 0m, riskTolerance: 0m, farmingScalingLean: 0m, decisionQuality: 0m, skirmishParticipation: 0m);
        var champion = Champion("Kayn", snowball: 1.0m, scaling: 1.0m, mechanical: 1.0m, macro: 1.0m, skillshot: 1.0m, combo: 1.0m, teamDependency: 1.0m, metaStrength: 0.95m);

        var fitScore = FitScoreEngine.Compute(performance, style, champion);
        var recommendation = RecommendationBucketer.Classify(fitScore, champion.ChampionName);

        Assert.Equal(ChampionFitBucket.Avoid, recommendation.Bucket);
        Assert.Equal(0m, recommendation.FitScore);
        Assert.Equal(0.95m, recommendation.MetaStrengthScore);
        Assert.Equal(6, recommendation.Improvements.Count);
        Assert.Empty(recommendation.Strengths);
    }
}
