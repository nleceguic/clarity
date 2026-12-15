using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.Knowledge.Models;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Orchestrates all twelve Spec §14.1 MVP jungle decision-type detectors.
///
/// Phase 9a (gank, invade, objective contest, recall, reset) is driven entirely by ground-truth
/// Timeline events/frames, never by the participant's knowledge state — "did a gank happen" is a fact
/// about the world, not a belief about it. Phase 9b (countergank, counterjungle, dive, chase,
/// rotation/pathing, tempo decision, conversion-of-advantage) follows the identical principle.
/// <c>knowledgeObservations</c> is accepted (to match the pipeline shape this task specified) but
/// deliberately not read here; knowledge state is what <see cref="IDecisionScorer"/> uses to separate
/// observable-score from true-state-score for an already-detected decision point, not what decides
/// whether one exists in the first place.
///
/// Non-duplication across detectors (Phase 9b's explicit requirement — inspect this before adding any
/// further decision type): the twelve detectors fall into two groups.
/// - Nine "specific" detectors (gank, countergank, invade, counterjungle, objective contest, recall,
///   reset, dive, chase) each require their own distinct ground-truth evidence and run unconditionally.
///   Three genuinely-overlapping pairs are made mutually exclusive at the source: Gank/Countergank
///   (<see cref="GankDetector"/> excludes any kill or observer death <see cref="CountergankDetector"/>
///   can also explain)
///   and Invade/Counterjungle (<see cref="InvadeDetector"/> excludes any crossing
///   <see cref="CounterjungleDetector"/> can also explain) — both cases are literally the same single
///   action mislabeled two ways. Dive/Chase are deliberately NOT excluded from co-occurring with
///   Gank/Countergank on the same kill — a dive or a chase is something that happens AS an escalation
///   of a gank, not a relabeling of the same choice (see each detector's own doc comment).
///   Ganks inferred without a kill the observer took part in (observer death, ally death, presence)
///   are the one exception: <see cref="GankDetector"/> drops them when a Countergank, Dive or Chase
///   already covers the same engagement, since without a kill there is nothing to escalate from.
/// - Three "broad" detectors (rotation/pathing, tempo decision, conversion-of-advantage) are the most
///   generic Phase 9b types and run LAST, receiving the timestamp set already claimed by all nine
///   specific detectors as an exclusion set — they defer to a more specific label whenever one already
///   explains the same moment, per this phase's "prefer conservative detection" instruction.
/// </summary>
public sealed class DecisionPointDetector : IDecisionPointDetector
{
    public static readonly EngineVersion CurrentEngineVersion = new(1, 2, 0);

    public IReadOnlyList<DetectedDecisionPoint> DetectDecisionPoints(
        ReconstructedTimeline timeline, int participantId, IReadOnlyList<KnowledgeObservation> knowledgeObservations)
    {
        var specific = new List<DetectedDecisionPoint>();
        specific.AddRange(GankDetector.Detect(timeline, participantId));
        specific.AddRange(CountergankDetector.Detect(timeline, participantId));
        specific.AddRange(InvadeDetector.Detect(timeline, participantId));
        specific.AddRange(CounterjungleDetector.Detect(timeline, participantId));
        specific.AddRange(ObjectiveContestDetector.Detect(timeline, participantId));
        specific.AddRange(RecallDetector.Detect(timeline, participantId));
        specific.AddRange(ResetDetector.Detect(timeline, participantId));
        specific.AddRange(DiveDetector.Detect(timeline, participantId));
        specific.AddRange(ChaseDetector.Detect(timeline, participantId));

        var claimedTimestamps = specific.Select(c => c.TimestampMs).ToHashSet();

        var broad = new List<DetectedDecisionPoint>();
        broad.AddRange(RotationPathingDetector.Detect(timeline, participantId, claimedTimestamps));
        broad.AddRange(TempoDecisionDetector.Detect(timeline, participantId, claimedTimestamps));
        broad.AddRange(ConversionOfAdvantageDetector.Detect(timeline, participantId, claimedTimestamps));

        return specific.Concat(broad).OrderBy(r => r.TimestampMs).ToList();
    }
}
