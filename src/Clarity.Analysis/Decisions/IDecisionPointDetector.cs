using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.Knowledge.Models;

namespace Clarity.Analysis.Decisions;

public interface IDecisionPointDetector
{
    /// <summary>
    /// Pure — no I/O. Scans <paramref name="timeline"/> for the Phase 9a MVP subset of Spec §14.1's
    /// decision types (gank, invade, objective contest, recall, reset) for <paramref name="participantId"/>.
    /// <paramref name="knowledgeObservations"/> is accepted to match this task's specified shape, but
    /// is not branched on by any of the five detectors this phase — see
    /// <see cref="DecisionPointDetector"/>'s doc comment for why detection existence is a ground-truth
    /// question, not a knowledge-state one.
    /// </summary>
    IReadOnlyList<DetectedDecisionPoint> DetectDecisionPoints(
        ReconstructedTimeline timeline, int participantId, IReadOnlyList<KnowledgeObservation> knowledgeObservations);
}
