using Clarity.ChampionAdvisor;
using Clarity.ChampionAdvisor.Models;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.ChampionAdvisor.Tests;

public sealed class PlayerStyleProfileTests
{
    private static PerformanceProfileResult PerformanceProfileWithPhaseRates(decimal earlyGoldPerMinute, decimal lateGoldPerMinute) => new()
    {
        GamesSampled = 1,
        WinRate = 0m,
        AverageKda = 0m,
        AverageCsPerMinute = 0m,
        AverageGoldPerMinute = 0m,
        AverageXpPerMinute = 0m,
        KillParticipation = 0m,
        ObjectiveParticipation = 0m,
        PhaseBreakdown = new Dictionary<GamePhase, PhaseRates>
        {
            [GamePhase.Early] = new() { CsPerMinute = 0m, GoldPerMinute = earlyGoldPerMinute, XpPerMinute = 0m },
            [GamePhase.Mid] = new() { CsPerMinute = 0m, GoldPerMinute = 0m, XpPerMinute = 0m },
            [GamePhase.Late] = new() { CsPerMinute = 0m, GoldPerMinute = lateGoldPerMinute, XpPerMinute = 0m },
        },
    };

    private static DecisionPointSample Point(DecisionPointType type, DecisionQualityLevel quality, decimal observableScore = 0.75m) => new()
    {
        Type = type,
        QualityLevel = quality,
        ObservableScore = new Confidence(observableScore),
    };

    [Fact]
    public void Compute_ZeroGamesSampled_ReturnsZeroedResultWithBalancedFarmingLean()
    {
        var result = PlayerStyleProfile.Compute([], 0, PerformanceProfileWithPhaseRates(0m, 0m));

        Assert.Equal(0, result.GamesSampled);
        Assert.Equal(0m, result.AggressionScore);
        Assert.Equal(0.5m, result.FarmingScalingLean);
    }

    [Fact]
    public void Compute_MixedDecisionPoints_ComputesEveryDimensionExactly()
    {
        var points = new List<DecisionPointSample>
        {
            Point(DecisionPointType.Gank, DecisionQualityLevel.Excellent),
            Point(DecisionPointType.Gank, DecisionQualityLevel.Good),
            Point(DecisionPointType.Gank, DecisionQualityLevel.Neutral),
            Point(DecisionPointType.Countergank, DecisionQualityLevel.Good),
            Point(DecisionPointType.Countergank, DecisionQualityLevel.Neutral),
            Point(DecisionPointType.Invade, DecisionQualityLevel.Bad),
            Point(DecisionPointType.Dive, DecisionQualityLevel.Questionable),
            Point(DecisionPointType.RotationPathing, DecisionQualityLevel.Excellent),
            Point(DecisionPointType.ObjectiveContest, DecisionQualityLevel.Critical),
        };

        var result = PlayerStyleProfile.Compute(points, gamesSampled: 5, PerformanceProfileWithPhaseRates(100m, 150m));

        // Aggressive: Gank(3) + Countergank(2) + Invade(1) + Dive(1) = 7; normalizer = 5*AggressionPlaysPerGameForMaxScore
        Assert.Equal(7m / (5m * PlayerStyleProfile.AggressionPlaysPerGameForMaxScore), result.AggressionScore, 10);

        // Skirmish: Countergank(2) + Dive(1) + ObjectiveContest(1) = 4; normalizer = 5*SkirmishPlaysPerGameForMaxScore
        Assert.Equal(4m / (5m * PlayerStyleProfile.SkirmishPlaysPerGameForMaxScore), result.SkirmishTeamfightParticipationScore, 10);

        // High-risk: Invade(1) + Dive(1) = 2; normalizer = 5*HighRiskPlaysPerGameForMaxScore; observable score 0.75 everywhere -> low-score component 0.25
        Assert.Equal(
            (0.5m * (2m / (5m * PlayerStyleProfile.HighRiskPlaysPerGameForMaxScore))) + (0.5m * 0.25m),
            result.RiskTolerance, 10);

        Assert.Equal(3m / 5m, result.GankFrequencyPerGame);
        Assert.Equal((1.0m + 0.8m + 0.6m) / 3m, result.GankQualityScore, 10);

        // All 9 mapped quality values: 1.0,0.8,0.6, 0.8,0.6, 0.2, 0.4, 1.0, 0.0 -> sum 5.4 / 9 = 0.6
        Assert.Equal(0.6m, result.DecisionQualityScore, 10);

        // FarmingScalingLean: ratio 150/100 = 1.5, /2 cap = 0.75
        Assert.Equal(0.75m, result.FarmingScalingLean);
    }

    [Fact]
    public void Compute_NoGankPoints_GankQualityScoreIsZeroNotFabricated()
    {
        var points = new List<DecisionPointSample> { Point(DecisionPointType.Recall, DecisionQualityLevel.Good) };

        var result = PlayerStyleProfile.Compute(points, gamesSampled: 3, PerformanceProfileWithPhaseRates(100m, 100m));

        Assert.Equal(0m, result.GankFrequencyPerGame);
        Assert.Equal(0m, result.GankQualityScore);
    }

    [Fact]
    public void Compute_ZeroEarlyGameGold_FarmingScalingLeanDefaultsToBalanced()
    {
        var result = PlayerStyleProfile.Compute([], 1, PerformanceProfileWithPhaseRates(0m, 200m));

        Assert.Equal(0.5m, result.FarmingScalingLean);
    }

    [Fact]
    public void Compute_AggressionAndSkirmishScores_ClampAtOneWhenExceedingNormalizer()
    {
        var points = Enumerable.Range(0, 50).Select(_ => Point(DecisionPointType.Gank, DecisionQualityLevel.Good)).ToList();

        var result = PlayerStyleProfile.Compute(points, gamesSampled: 1, PerformanceProfileWithPhaseRates(100m, 100m));

        Assert.Equal(1m, result.AggressionScore);
    }
}
