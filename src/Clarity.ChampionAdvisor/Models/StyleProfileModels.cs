using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.ChampionAdvisor.Models;

/// <summary>
/// One persisted <c>Clarity.Domain.Entities.DecisionPoint</c>'s facts, flattened for the style
/// profile engine. Deliberately carries only the Decision Engine's own OUTPUT (type + quality +
/// observable score) — never raw stats — per Spec §18.1's explicit requirement that gank
/// frequency/quality (and, by the same logic, every other style dimension) be sourced from the
/// Decision Engine, not derived independently from box-score numbers.
/// </summary>
public sealed record DecisionPointSample
{
    public required DecisionPointType Type { get; init; }
    public required DecisionQualityLevel QualityLevel { get; init; }
    public required Confidence ObservableScore { get; init; }
}

/// <summary>Output of <see cref="Clarity.ChampionAdvisor.PlayerStyleProfile"/> (Spec §18.1b). Every score is a decimal in [0,1] unless noted otherwise.</summary>
public sealed record StyleProfileResult
{
    public required int GamesSampled { get; init; }
    public required decimal AggressionScore { get; init; }
    public required decimal FarmingScalingLean { get; init; }
    public required decimal GankFrequencyPerGame { get; init; }
    public required decimal GankQualityScore { get; init; }
    public required decimal SkirmishTeamfightParticipationScore { get; init; }
    public required decimal RiskTolerance { get; init; }

    /// <summary>Average decision quality across every sampled decision point (all types) — not itself a named §18.1b dimension, but the direct input <see cref="Clarity.ChampionAdvisor.FitScoreEngine"/>'s MacroFit term needs.</summary>
    public required decimal DecisionQualityScore { get; init; }
}
