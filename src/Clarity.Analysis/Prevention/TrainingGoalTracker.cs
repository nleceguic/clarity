using Clarity.Domain.Entities;

namespace Clarity.Analysis.Prevention;

/// <summary>Verdict of one <see cref="TrainingGoalTracker.Evaluate"/> call — never auto-deletes anything (Spec §17.2: Clarity "proposes" retirement, it does not decide it).</summary>
public enum TrainingGoalTrackingOutcome
{
    NoChange,
    ProposeRetirement,
    WithdrawProposal,
}

/// <summary>
/// Spec §17.2: "automatically proposed for retirement once the underlying pattern's trend turns
/// DECREASING for a sustained window." Pure, no I/O.
///
/// Persistence note: computing this requires the pattern's trend across the last
/// <see cref="SustainedDecreasingWindow"/> recomputations, but <see cref="Pattern"/> is a mutable,
/// in-place-updated row (Phase 11) with no retained trend history — there is no "pattern_trend_history"
/// table, and adding one is outside this phase's authorized scope ("only touch... the root_causes/
/// prevention_rules/training_goals persistence wiring"). This class is therefore implemented and
/// tested as a pure function over an explicit, caller-supplied trend history
/// (<paramref name="recentTrendsChronological"/>) rather than silently faking a shorter window against
/// a single stored value — it is not wired into AnalysisPipelineOrchestrator this phase for that
/// reason (documented, not hidden), and will plug in directly once trend history is persisted
/// somewhere.
/// </summary>
public sealed class TrainingGoalTracker
{
    public const int SustainedDecreasingWindow = 3;

    public TrainingGoalTrackingOutcome Evaluate(IReadOnlyList<PatternTrend> recentTrendsChronological, bool isAlreadyProposedForRetirement)
    {
        var sustainedDecreasing =
            recentTrendsChronological.Count >= SustainedDecreasingWindow &&
            recentTrendsChronological.TakeLast(SustainedDecreasingWindow).All(t => t == PatternTrend.Decreasing);

        if (sustainedDecreasing && !isAlreadyProposedForRetirement)
        {
            return TrainingGoalTrackingOutcome.ProposeRetirement;
        }

        if (isAlreadyProposedForRetirement && recentTrendsChronological.Count > 0 && recentTrendsChronological[^1] == PatternTrend.Increasing)
        {
            return TrainingGoalTrackingOutcome.WithdrawProposal;
        }

        return TrainingGoalTrackingOutcome.NoChange;
    }
}
