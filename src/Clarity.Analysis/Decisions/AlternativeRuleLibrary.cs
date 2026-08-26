using Clarity.Analysis.Decisions.Models;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Small, deterministic, decision-type-specific candidate-alternative library (Spec §14.2's "rule-
/// derived candidate set" — e.g. for a gank: "farm instead," "go to other lane," "recall instead," the
/// spec's own worked example). Never generated via an AI/LLM call (Principle 4, this phase's explicit
/// constraint). Counterfactual values are fixed, type-level MVP baselines, not yet tuned per-instance
/// — a deliberately coarse placeholder (Confidence is kept low/moderate to reflect that), left as a
/// clear direction for Phase 9b+/V2 refinement (the spec's own roadmap allows learned counterfactual
/// value estimation only at V2).
/// </summary>
public static class AlternativeRuleLibrary
{
    public const decimal FarmBaselineValue = 0.45m;
    public const decimal RecallBaselineValue = 0.40m;
    public const decimal OtherLaneBaselineValue = 0.42m;
    public const decimal WardBaselineValue = 0.40m;
    public const decimal ConcedeBaselineValue = 0.50m;
    public const decimal DelayGroupValue = 0.48m;
    public const decimal ContinueClearValue = 0.40m;
    public const decimal GankInsteadValue = 0.45m;
    public const decimal DisengageValue = 0.50m;
    public const decimal ArriveEarlierValue = 0.55m;
    public const decimal ContestAnotherCampValue = 0.42m;
    public const decimal WaitForWaveValue = 0.48m;
    public const decimal TakeAnotherObjectiveValue = 0.50m;
    public const decimal AlternateRouteValue = 0.45m;
    public const decimal RemainInAreaValue = 0.42m;
    public const decimal InvadeInsteadValue = 0.45m;
    public const decimal PushInsteadValue = 0.48m;

    private static readonly Confidence LowConfidence = new(0.30m);
    private static readonly Confidence ModerateConfidence = new(0.45m);

    public static IReadOnlyList<ScoredAlternative> ForGank() =>
    [
        new ScoredAlternative { Description = "Farm/clear jungle camps instead", CounterfactualValue = FarmBaselineValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Path to a different lane instead", CounterfactualValue = OtherLaneBaselineValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Recall to reset instead of committing", CounterfactualValue = RecallBaselineValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForInvade() =>
    [
        new ScoredAlternative { Description = "Farm own jungle instead", CounterfactualValue = FarmBaselineValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Ward the entrance instead of invading", CounterfactualValue = WardBaselineValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Path to a lane instead", CounterfactualValue = OtherLaneBaselineValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForObjectiveContest() =>
    [
        new ScoredAlternative { Description = "Concede the objective and take map priority elsewhere", CounterfactualValue = ConcedeBaselineValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Vision-deny without fully committing", CounterfactualValue = WardBaselineValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Delay and group with team first", CounterfactualValue = DelayGroupValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForRecall() =>
    [
        new ScoredAlternative { Description = "Continue farming a bit longer before recalling", CounterfactualValue = ContinueClearValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Gank a lane before recalling", CounterfactualValue = GankInsteadValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Ward before recalling", CounterfactualValue = WardBaselineValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForReset() =>
    [
        new ScoredAlternative { Description = "Continue jungle clear before resetting", CounterfactualValue = ContinueClearValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Gank a lane before resetting", CounterfactualValue = GankInsteadValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Contest an objective before resetting", CounterfactualValue = ConcedeBaselineValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForCountergank() =>
    [
        new ScoredAlternative { Description = "Continue farming instead of intervening", CounterfactualValue = ContinueClearValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Disengage and let the lane play it out", CounterfactualValue = DisengageValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Arrive earlier to prevent the engagement outright", CounterfactualValue = ArriveEarlierValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForCounterjungle() =>
    [
        new ScoredAlternative { Description = "Farm own jungle instead", CounterfactualValue = FarmBaselineValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Contest a different camp instead", CounterfactualValue = ContestAnotherCampValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Recall instead of contesting", CounterfactualValue = RecallBaselineValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForDive() =>
    [
        new ScoredAlternative { Description = "Disengage at tower range instead of diving", CounterfactualValue = DisengageValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Wait for the wave to open the tower first", CounterfactualValue = WaitForWaveValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Take another objective instead", CounterfactualValue = TakeAnotherObjectiveValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForChase() =>
    [
        new ScoredAlternative { Description = "Disengage instead of continuing the chase", CounterfactualValue = DisengageValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Reset instead of chasing", CounterfactualValue = RecallBaselineValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Take a nearby objective instead", CounterfactualValue = TakeAnotherObjectiveValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForRotationPathing() =>
    [
        new ScoredAlternative { Description = "Take an alternate route to the same destination", CounterfactualValue = AlternateRouteValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Remain in the current area instead", CounterfactualValue = RemainInAreaValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForTempoDecision() =>
    [
        new ScoredAlternative { Description = "Recall instead", CounterfactualValue = RecallBaselineValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Farm instead", CounterfactualValue = FarmBaselineValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Take an objective instead", CounterfactualValue = TakeAnotherObjectiveValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Gank a lane instead", CounterfactualValue = GankInsteadValue, Confidence = LowConfidence },
    ];

    public static IReadOnlyList<ScoredAlternative> ForConversionOfAdvantage() =>
    [
        new ScoredAlternative { Description = "Take an objective instead", CounterfactualValue = TakeAnotherObjectiveValue, Confidence = ModerateConfidence },
        new ScoredAlternative { Description = "Invade instead", CounterfactualValue = InvadeInsteadValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Push a lane instead", CounterfactualValue = PushInsteadValue, Confidence = LowConfidence },
        new ScoredAlternative { Description = "Reset instead of pressing the advantage", CounterfactualValue = RecallBaselineValue, Confidence = LowConfidence },
    ];
}
