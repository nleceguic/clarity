using Clarity.ChampionAdvisor.Models;

namespace Clarity.ChampionAdvisor;

/// <summary>
/// Combines a player's performance + style profile with one champion's characteristics into a Fit
/// Score (Spec §18.2). This is a documented, reviewable weighted formula, not a black box — every
/// sub-score below is a named, independently testable dimension, and the weights are public
/// constants that sum to 1.0.
///
/// <see cref="ChampionCharacteristics.MetaStrength"/> never enters this formula. It travels through
/// <see cref="FitScoreResult.MetaStrengthScore"/> as a pass-through, kept fully separate — a champion
/// can be simultaneously the strongest pick of the patch and a poor personal fit, and this engine
/// must never blend the two into one number (Spec §18.2, this phase's explicit requirement).
///
/// Dimension formulas (all inputs and outputs are decimals in [0,1]):
///
/// - AggressionFit = 1 - |PlayerAggressionInput - Champion.SnowballPotential|, where
///   PlayerAggressionInput = average(StyleProfile.AggressionScore, StyleProfile.RiskTolerance).
///   High-snowball champions reward aggressive, risk-tolerant play; a mismatch in either direction
///   (passive player on a snowball champion, or aggressive player on a passive-scaling champion)
///   lowers the score symmetrically.
///
/// - ScalingFit = 1 - |StyleProfile.FarmingScalingLean - Champion.ScalingCurve|. Symmetric distance:
///   a heavy-scaling player fits a heavy-scaling champion; an early-focused player fits an early
///   champion.
///
/// - MechanicalFit = 1 - (1 - PlayerSkillProxy) * Champion.MechanicalDifficulty, where
///   PlayerSkillProxy = clamp(PerformanceProfile.AverageKda / SkillProxyKdaScale, 0, 1). This is
///   asymmetric by design: a high-skill-proxy player is barely penalized by high mechanical demand,
///   but a low-skill-proxy player is penalized in direct proportion to how demanding the champion is.
///   A mechanically simple champion (MechanicalDifficulty near 0) is a safe fit for anyone regardless
///   of proxy.
///
/// - MacroFit = 1 - (1 - StyleProfile.DecisionQualityScore) * Champion.MacroComplexity. Same
///   asymmetric shape as MechanicalFit, using the Decision Engine's own average quality score (never
///   raw stats) as the player-skill term, per Spec §18.1's requirement.
///
/// - SkillshotComboFit = 1 - (1 - PlayerSkillProxy) * average(Champion.SkillshotDependency,
///   Champion.ComboComplexity). Same asymmetric shape, applied to the two kit-execution dimensions
///   together since both draw on the same underlying "PlayerSkillProxy" for MVP.
///
/// - TeamDependencyFit = 1 - max(0, Champion.TeamDependency - StyleProfile.SkirmishTeamfightParticipationScore).
///   Asymmetric the other way: a champion that needs a lot of teammate involvement is only a poor fit
///   for a player who does NOT already show up to skirmishes/teamfights — a highly-participating
///   player is never penalized for picking a low-team-dependency champion.
/// </summary>
public static class FitScoreEngine
{
    public const decimal AggressionWeight = 0.20m;
    public const decimal ScalingWeight = 0.20m;
    public const decimal MechanicalWeight = 0.15m;
    public const decimal MacroWeight = 0.15m;
    public const decimal SkillshotComboWeight = 0.15m;
    public const decimal TeamDependencyWeight = 0.15m;

    /// <summary>Average KDA at or above which <see cref="PlayerSkillProxy"/> saturates to 1.0.</summary>
    public const decimal SkillProxyKdaScale = 4.0m;

    public static FitScoreResult Compute(PerformanceProfileResult performanceProfile, StyleProfileResult styleProfile, ChampionCharacteristics champion)
    {
        var skillProxy = PlayerSkillProxy(performanceProfile);
        var aggressionInput = (styleProfile.AggressionScore + styleProfile.RiskTolerance) / 2m;

        var facts = new List<FitDimensionFact>
        {
            new()
            {
                Dimension = "Aggression",
                PlayerValue = aggressionInput,
                ChampionValue = champion.SnowballPotential,
                FitContribution = 1m - Math.Abs(aggressionInput - champion.SnowballPotential),
            },
            new()
            {
                Dimension = "Scaling",
                PlayerValue = styleProfile.FarmingScalingLean,
                ChampionValue = champion.ScalingCurve,
                FitContribution = 1m - Math.Abs(styleProfile.FarmingScalingLean - champion.ScalingCurve),
            },
            new()
            {
                Dimension = "Mechanical",
                PlayerValue = skillProxy,
                ChampionValue = champion.MechanicalDifficulty,
                FitContribution = 1m - ((1m - skillProxy) * champion.MechanicalDifficulty),
            },
            new()
            {
                Dimension = "Macro",
                PlayerValue = styleProfile.DecisionQualityScore,
                ChampionValue = champion.MacroComplexity,
                FitContribution = 1m - ((1m - styleProfile.DecisionQualityScore) * champion.MacroComplexity),
            },
            new()
            {
                Dimension = "SkillshotCombo",
                PlayerValue = skillProxy,
                ChampionValue = (champion.SkillshotDependency + champion.ComboComplexity) / 2m,
                FitContribution = 1m - ((1m - skillProxy) * ((champion.SkillshotDependency + champion.ComboComplexity) / 2m)),
            },
            new()
            {
                Dimension = "TeamDependency",
                PlayerValue = styleProfile.SkirmishTeamfightParticipationScore,
                ChampionValue = champion.TeamDependency,
                FitContribution = 1m - Math.Max(0m, champion.TeamDependency - styleProfile.SkirmishTeamfightParticipationScore),
            },
        };

        var weighted =
            (facts[0].FitContribution * AggressionWeight)
            + (facts[1].FitContribution * ScalingWeight)
            + (facts[2].FitContribution * MechanicalWeight)
            + (facts[3].FitContribution * MacroWeight)
            + (facts[4].FitContribution * SkillshotComboWeight)
            + (facts[5].FitContribution * TeamDependencyWeight);

        return new FitScoreResult
        {
            FitScore = Math.Clamp(weighted, 0m, 1m),
            MetaStrengthScore = champion.MetaStrength,
            DimensionFacts = facts,
        };
    }

    public static decimal PlayerSkillProxy(PerformanceProfileResult performanceProfile) =>
        Math.Clamp(performanceProfile.AverageKda / SkillProxyKdaScale, 0m, 1m);
}
