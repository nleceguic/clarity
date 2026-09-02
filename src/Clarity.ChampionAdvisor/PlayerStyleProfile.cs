using Clarity.ChampionAdvisor.Models;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.ChampionAdvisor;

/// <summary>
/// Computes the style profile (Spec §18.1b): aggression, farming/scaling lean, gank frequency/
/// quality, skirmish/teamfight participation, and risk tolerance. Gank frequency/quality and every
/// other proactive-play dimension are sourced from persisted <c>DecisionPoint</c> records (the
/// Decision Engine's own output — Spec §18.1's explicit requirement), never from raw stats;
/// farming/scaling lean is the one dimension that legitimately needs the performance profile's
/// phase-split CS/gold curve (Spec §18.1a), so it is taken as a second input rather than
/// independently re-derived.
/// </summary>
public static class PlayerStyleProfile
{
    /// <summary>Decision point types counted as a proactive/aggressive play for <see cref="StyleProfileResult.AggressionScore"/>.</summary>
    public static readonly IReadOnlySet<DecisionPointType> AggressiveTypes = new HashSet<DecisionPointType>
    {
        DecisionPointType.Gank,
        DecisionPointType.Countergank,
        DecisionPointType.Invade,
        DecisionPointType.Counterjungle,
        DecisionPointType.Dive,
        DecisionPointType.Chase,
    };

    /// <summary>Decision point types counted toward <see cref="StyleProfileResult.SkirmishTeamfightParticipationScore"/> — multi-participant contests, as opposed to solo pathing/economy decisions.</summary>
    public static readonly IReadOnlySet<DecisionPointType> SkirmishTypes = new HashSet<DecisionPointType>
    {
        DecisionPointType.Countergank,
        DecisionPointType.Dive,
        DecisionPointType.ObjectiveContest,
        DecisionPointType.Chase,
    };

    /// <summary>Decision point types treated as inherently higher-risk (deep enemy territory or an all-in commitment) for <see cref="StyleProfileResult.RiskTolerance"/>.</summary>
    public static readonly IReadOnlySet<DecisionPointType> HighRiskTypes = new HashSet<DecisionPointType>
    {
        DecisionPointType.Invade,
        DecisionPointType.Dive,
        DecisionPointType.Counterjungle,
    };

    /// <summary>
    /// Expected aggressive plays per game for a player at the top of the aggression scale — the
    /// normalizer <see cref="AggressionScore"/> divides by. A tunable heuristic constant, not derived
    /// from data — but the original v0 guess (6.0) turned out to sit well below the Decision Engine's
    /// real observed output (a genuinely active jungler produces ~7 aggressive-type decision points
    /// per game against these production taxonomy weights), saturating this dimension to exactly 1.0
    /// for essentially every real player and collapsing FitScoreEngine's Aggression/TeamDependency
    /// terms to the same constant for every champion. Raised so a real, active player's score has
    /// headroom below the ceiling again.
    /// </summary>
    public const decimal AggressionPlaysPerGameForMaxScore = 10.0m;

    /// <summary>Expected skirmish/teamfight decision points per game for a player at the top of the participation scale — same recalibration and reasoning as <see cref="AggressionPlaysPerGameForMaxScore"/>.</summary>
    public const decimal SkirmishPlaysPerGameForMaxScore = 10.0m;

    /// <summary>Expected high-risk decision points per game for a player at the top of the risk-tolerance-from-frequency half of the formula — same recalibration and reasoning as <see cref="AggressionPlaysPerGameForMaxScore"/>.</summary>
    public const decimal HighRiskPlaysPerGameForMaxScore = 6.0m;

    /// <summary>Weight given to high-risk-play frequency in <see cref="StyleProfileResult.RiskTolerance"/>; the remainder goes to how far below 1.0 the player's average observable-success score runs (Spec §18.1b: risk tolerance is about willingly taking lower-probability plays, not just playing "aggressive" decision types).</summary>
    public const decimal RiskToleranceFrequencyWeight = 0.5m;

    /// <summary>Late-game-to-early-game gold-per-minute ratio that maps to a maximal (1.0) <see cref="StyleProfileResult.FarmingScalingLean"/>. A ratio of 1.0 (flat output) maps to 0.5 (balanced); 0.0 maps to 0.0 (fully front-loaded/aggressive).</summary>
    public const decimal FarmingScalingLeanRatioCap = 2.0m;

    public static StyleProfileResult Compute(IReadOnlyList<DecisionPointSample> decisionPoints, int gamesSampled, PerformanceProfileResult performanceProfile)
    {
        if (gamesSampled <= 0)
        {
            return new StyleProfileResult
            {
                GamesSampled = 0,
                AggressionScore = 0m,
                FarmingScalingLean = 0.5m,
                GankFrequencyPerGame = 0m,
                GankQualityScore = 0m,
                SkirmishTeamfightParticipationScore = 0m,
                RiskTolerance = 0m,
                DecisionQualityScore = 0m,
            };
        }

        var aggressiveCount = decisionPoints.Count(d => AggressiveTypes.Contains(d.Type));
        var skirmishCount = decisionPoints.Count(d => SkirmishTypes.Contains(d.Type));
        var highRiskCount = decisionPoints.Count(d => HighRiskTypes.Contains(d.Type));
        var gankPoints = decisionPoints.Where(d => d.Type == DecisionPointType.Gank).ToList();

        var aggressionScore = Math.Clamp(aggressiveCount / (gamesSampled * AggressionPlaysPerGameForMaxScore), 0m, 1m);
        var skirmishScore = Math.Clamp(skirmishCount / (gamesSampled * SkirmishPlaysPerGameForMaxScore), 0m, 1m);
        var highRiskFrequencyScore = Math.Clamp(highRiskCount / (gamesSampled * HighRiskPlaysPerGameForMaxScore), 0m, 1m);

        var averageObservableScore = decisionPoints.Count == 0
            ? 1m
            : decisionPoints.Average(d => d.ObservableScore.Value);
        var lowObservableScoreComponent = 1m - averageObservableScore;
        var riskTolerance = (RiskToleranceFrequencyWeight * highRiskFrequencyScore)
            + ((1m - RiskToleranceFrequencyWeight) * lowObservableScoreComponent);

        var gankQualityScore = gankPoints.Count == 0
            ? 0m
            : gankPoints.Average(d => MapQualityToScore(d.QualityLevel));

        var decisionQualityScore = decisionPoints.Count == 0
            ? 0m
            : decisionPoints.Average(d => MapQualityToScore(d.QualityLevel));

        return new StyleProfileResult
        {
            GamesSampled = gamesSampled,
            AggressionScore = aggressionScore,
            FarmingScalingLean = ComputeFarmingScalingLean(performanceProfile),
            GankFrequencyPerGame = (decimal)gankPoints.Count / gamesSampled,
            GankQualityScore = gankQualityScore,
            SkirmishTeamfightParticipationScore = skirmishScore,
            RiskTolerance = Math.Clamp(riskTolerance, 0m, 1m),
            DecisionQualityScore = decisionQualityScore,
        };
    }

    private static decimal ComputeFarmingScalingLean(PerformanceProfileResult performanceProfile)
    {
        var early = performanceProfile.PhaseBreakdown[GamePhase.Early].GoldPerMinute;
        var late = performanceProfile.PhaseBreakdown[GamePhase.Late].GoldPerMinute;

        if (early == 0m)
        {
            return 0.5m;
        }

        var ratio = late / early;
        return Math.Clamp(ratio / FarmingScalingLeanRatioCap, 0m, 1m);
    }

    /// <summary>Maps the six-level <see cref="DecisionQualityLevel"/> onto an evenly-spaced [0,1] scale (Critical=0.0 … Excellent=1.0).</summary>
    public static decimal MapQualityToScore(DecisionQualityLevel level) => level switch
    {
        DecisionQualityLevel.Critical => 0.0m,
        DecisionQualityLevel.Bad => 0.2m,
        DecisionQualityLevel.Questionable => 0.4m,
        DecisionQualityLevel.Neutral => 0.6m,
        DecisionQualityLevel.Good => 0.8m,
        DecisionQualityLevel.Excellent => 1.0m,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
    };
}
