using Clarity.ChampionAdvisor;
using Clarity.ChampionAdvisor.Models;

namespace Clarity.ChampionAdvisor.Tests;

public sealed class FitScoreEngineTests
{
    private static PerformanceProfileResult Performance(decimal averageKda) => new()
    {
        GamesSampled = 1,
        WinRate = 0.5m,
        AverageKda = averageKda,
        AverageCsPerMinute = 0m,
        AverageGoldPerMinute = 0m,
        AverageXpPerMinute = 0m,
        KillParticipation = 0m,
        ObjectiveParticipation = 0m,
        PhaseBreakdown = new Dictionary<GamePhase, PhaseRates>
        {
            [GamePhase.Early] = new() { CsPerMinute = 0m, GoldPerMinute = 0m, XpPerMinute = 0m },
            [GamePhase.Mid] = new() { CsPerMinute = 0m, GoldPerMinute = 0m, XpPerMinute = 0m },
            [GamePhase.Late] = new() { CsPerMinute = 0m, GoldPerMinute = 0m, XpPerMinute = 0m },
        },
    };

    private static StyleProfileResult Style(decimal aggression, decimal riskTolerance, decimal farmingScalingLean, decimal decisionQuality, decimal skirmishParticipation) => new()
    {
        GamesSampled = 1,
        AggressionScore = aggression,
        FarmingScalingLean = farmingScalingLean,
        GankFrequencyPerGame = 0m,
        GankQualityScore = 0m,
        SkirmishTeamfightParticipationScore = skirmishParticipation,
        RiskTolerance = riskTolerance,
        DecisionQualityScore = decisionQuality,
    };

    private static ChampionCharacteristics Champion(
        decimal snowball, decimal scaling, decimal mechanical, decimal macro, decimal skillshot, decimal combo, decimal teamDependency, decimal metaStrength) => new()
        {
            ChampionId = 1,
            ChampionName = "TestChampion",
            PatchVersion = "1.0",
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
    public void Weights_SumToOne()
    {
        var sum = FitScoreEngine.AggressionWeight + FitScoreEngine.ScalingWeight + FitScoreEngine.MechanicalWeight
            + FitScoreEngine.MacroWeight + FitScoreEngine.SkillshotComboWeight + FitScoreEngine.TeamDependencyWeight;

        Assert.Equal(1.0m, sum);
    }

    [Fact]
    public void Compute_EveryDimensionPerfectlyMatched_ReturnsFitScoreOfOne()
    {
        // Skill proxy saturates at 1.0 (AverageKda >= 4), which alone makes Mechanical/Macro/SkillshotCombo
        // perfect regardless of the champion's difficulty values.
        var performance = Performance(averageKda: 10m);
        var style = Style(aggression: 0.6m, riskTolerance: 0.6m, farmingScalingLean: 0.5m, decisionQuality: 1.0m, skirmishParticipation: 1.0m);
        var champion = Champion(snowball: 0.6m, scaling: 0.5m, mechanical: 0.9m, macro: 0.9m, skillshot: 0.9m, combo: 0.9m, teamDependency: 0.8m, metaStrength: 0.5m);

        var result = FitScoreEngine.Compute(performance, style, champion);

        Assert.Equal(1.0m, result.FitScore);
        Assert.Equal(6, result.DimensionFacts.Count);
        Assert.All(result.DimensionFacts, f => Assert.Equal(1.0m, f.FitContribution));
    }

    [Fact]
    public void Compute_HighMetaStrengthWithPoorPlayerFit_FitScoreStaysLowRegardlessOfMetaStrength()
    {
        // Every dimension is maximally mismatched: zero player skill/aggression/scaling/participation
        // against a champion that demands the opposite of all of them, while MetaStrength is high.
        var performance = Performance(averageKda: 0m);
        var style = Style(aggression: 0m, riskTolerance: 0m, farmingScalingLean: 0m, decisionQuality: 0m, skirmishParticipation: 0m);
        var champion = Champion(snowball: 1.0m, scaling: 1.0m, mechanical: 1.0m, macro: 1.0m, skillshot: 1.0m, combo: 1.0m, teamDependency: 1.0m, metaStrength: 0.95m);

        var result = FitScoreEngine.Compute(performance, style, champion);

        Assert.Equal(0m, result.FitScore);
        Assert.Equal(0.95m, result.MetaStrengthScore);
        Assert.True(result.FitScore < 0.35m, "A high meta-strength champion with zero player fit must still score as a poor fit.");
    }

    [Fact]
    public void Compute_DimensionFacts_CarryTheRawPlayerAndChampionValuesUsed()
    {
        var performance = Performance(averageKda: 4m);
        var style = Style(aggression: 0.4m, riskTolerance: 0.4m, farmingScalingLean: 0.3m, decisionQuality: 0.7m, skirmishParticipation: 0.2m);
        var champion = Champion(snowball: 0.4m, scaling: 0.3m, mechanical: 0.5m, macro: 0.5m, skillshot: 0.6m, combo: 0.4m, teamDependency: 0.2m, metaStrength: 0.6m);

        var result = FitScoreEngine.Compute(performance, style, champion);

        var aggression = result.DimensionFacts.Single(f => f.Dimension == "Aggression");
        Assert.Equal(0.4m, aggression.PlayerValue);
        Assert.Equal(0.4m, aggression.ChampionValue);
        Assert.Equal(1.0m, aggression.FitContribution);

        var skillshotCombo = result.DimensionFacts.Single(f => f.Dimension == "SkillshotCombo");
        Assert.Equal(1.0m, skillshotCombo.PlayerValue); // skill proxy saturated
        Assert.Equal(0.5m, skillshotCombo.ChampionValue); // average(0.6, 0.4)
    }
}
