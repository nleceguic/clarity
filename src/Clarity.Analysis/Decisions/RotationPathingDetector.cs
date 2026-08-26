using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic: Timeline-V5 has no route graph or "alternative path" data, so a ROTATION
/// candidate is approximated as a single large, deliberate positional jump between two consecutive
/// frames — a distance too large to be local skirmishing/repositioning, standing in for "a meaningful
/// alternative route or destination opportunity existed" (per the spec's explicit instruction, since
/// only a real cross-map commitment forecloses other options the way a genuine rotation decision does).
///
/// Decision window: the single frame-to-frame jump; anchored at the destination frame. Gated to after
/// <see cref="EligibleFromMs"/> (8:00 — post-laning-phase, when discrete macro rotations become a
/// distinct decision from routine early jungle pathing, which Gank/Invade/Counterjungle already cover).
///
/// Evidence required: a jump of at least <see cref="DistanceThresholdUnits"/> between consecutive
/// frames, past the eligible timestamp, AND the destination timestamp must not already be claimed by
/// one of the nine more specific detectors (gank/countergank/invade/counterjungle/objective
/// contest/recall/reset/dive/chase — passed in via <paramref name="excludedTimestamps"/> by
/// <see cref="DecisionPointDetector"/>). Rotation/Pathing is deliberately the most generic of the
/// Phase 9b types, so it only fires when nothing more specific already explains the same moment — the
/// conservative behavior this phase asks for.
///
/// What prevents detection: small/local moves; moves before the eligible timestamp; a destination
/// timestamp already explained by a more specific decision.
/// </summary>
public static class RotationPathingDetector
{
    public const int DistanceThresholdUnits = 6000;
    public const long EligibleFromMs = 480_000; // 8:00

    public static IReadOnlyList<DetectedDecisionPoint> Detect(
        ReconstructedTimeline timeline, int participantId, IReadOnlySet<long> excludedTimestamps)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null)
        {
            return [];
        }

        var ordered = observer.Frames.Where(f => f.Position is not null).OrderBy(f => f.Timestamp).ToList();
        var results = new List<DetectedDecisionPoint>();

        for (var i = 1; i < ordered.Count; i++)
        {
            var previous = ordered[i - 1];
            var current = ordered[i];

            if (current.Timestamp < EligibleFromMs || excludedTimestamps.Contains(current.Timestamp))
            {
                continue;
            }

            var distance = Geometry.Distance(previous.Position!, current.Position!);
            if (distance < DistanceThresholdUnits)
            {
                continue;
            }

            results.Add(new DetectedDecisionPoint
            {
                Type = DecisionPointType.RotationPathing,
                TimestampMs = current.Timestamp,
                ActionDescription = "Rotated to a distant area of the map",
                Details = new Dictionary<string, object?> { ["fromTimestamp"] = previous.Timestamp, ["distance"] = distance },
            });
        }

        return results;
    }
}
