using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.Errors.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Errors;

public interface IErrorClassifier
{
    /// <summary>
    /// Pure — no I/O, no AI/LLM call. Given one already-scored-and-classified decision point, returns
    /// zero or more <see cref="ClassifiedError"/> records (Spec §15 — a decision can genuinely be
    /// compound, e.g. a bad gank taken with stale information AND no vision support).
    /// </summary>
    IReadOnlyList<ClassifiedError> Classify(
        ReconstructedTimeline timeline, int participantId,
        DetectedDecisionPoint candidate, DecisionScoreResult score, DecisionQuality quality);
}
