using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.Knowledge.Models;

namespace Clarity.Analysis.Decisions;

public interface IDecisionScorer
{
    /// <summary>
    /// Pure — no I/O. Computes the Spec §14.2/REQ-DEC-002 three-level evaluation for one already-
    /// detected <paramref name="candidate"/>: an observable-score derived ONLY from
    /// <paramref name="knowledgeObservations"/> (the participant's knowledge-filtered state at
    /// <c>candidate.TimestampMs</c> — Principle 2/7), a true-state-score derived from the full
    /// ground-truth <paramref name="timeline"/>, a risk/reward/opportunity-cost breakdown, and at
    /// least one scored counterfactual alternative from <see cref="AlternativeRuleLibrary"/>.
    /// </summary>
    DecisionScoreResult ScoreDecision(
        ReconstructedTimeline timeline,
        int participantId,
        DetectedDecisionPoint candidate,
        IReadOnlyList<KnowledgeObservation> knowledgeObservations);
}
