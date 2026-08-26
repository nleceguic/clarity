using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.Errors.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Errors;

public interface IStrengthClassifier
{
    /// <summary>
    /// Pure — no I/O, no AI/LLM call. Mirrors <see cref="IErrorClassifier.Classify"/> exactly: given
    /// one already-scored-and-classified decision point, returns zero or more
    /// <see cref="ClassifiedStrength"/> records with the same evidence/confidence rigor (Principle 6).
    /// </summary>
    IReadOnlyList<ClassifiedStrength> Classify(
        ReconstructedTimeline timeline, int participantId,
        DetectedDecisionPoint candidate, DecisionScoreResult score, DecisionQuality quality);

    /// <summary>
    /// A second, whole-timeline signal with no natural per-decision anchor (Spec §16's "consistently
    /// good farming efficiency") — called once per participant, not once per candidate. This is an
    /// intentional architectural asymmetry with <see cref="IErrorClassifier"/> (whose one candidate-
    /// independent axis, MechanicalError, still anchors to a specific decision's timestamp via "died
    /// shortly after"), not a shortcut: jungle-clear efficiency has no single decision point to attach
    /// to at all, so forcing it through the per-candidate signature would mean fabricating a fake
    /// anchor. Held to the identical evidence/confidence standard as every other rule in both engines.
    /// </summary>
    IReadOnlyList<ClassifiedStrength> ClassifyJungleClearEfficiency(ReconstructedTimeline timeline, int participantId);
}
