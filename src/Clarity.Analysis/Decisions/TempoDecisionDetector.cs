using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic: a TEMPO_DECISION candidate is the observer P's next frame after ANY epic-
/// monster kill (<see cref="MonsterKilledEvent"/>, either team) that P was NOT part of — i.e. P's own
/// frame at-or-before the objective's kill timestamp was farther than
/// <see cref="ObjectiveContestDetector.ProximityRadiusUnits"/> from it. A big map-wide event just
/// resolved elsewhere and priority/tempo has shifted; what P does with that opening (farm, recall,
/// gank, invade, take a different objective, or just keep moving) is the tempo decision. If P WAS part
/// of the objective, that moment is already fully covered by ObjectiveContest — this detector is
/// mutually exclusive with it by construction (the proximity check is the opposite condition), not by
/// a shared exclusion set.
///
/// Decision window: starts at the objective kill; ends, and is anchored, at P's very next frame after
/// it — the first opportunity to observe what P chose to do with the opened tempo.
///
/// Evidence required: a real epic-objective kill event; P demonstrably distant from it; a following
/// frame to anchor to. This is deliberately the most permissive of the Phase 9b detectors (Spec §14.1
/// frames Tempo Decision as a meta-choice among several concrete actions), so it defers to any of the
/// nine more specific detectors that also explain the same following frame (via
/// <paramref name="excludedTimestamps"/>) rather than double-reporting the same moment.
///
/// What prevents detection: P was near the objective (covered by ObjectiveContest instead); no frame
/// exists after the objective; the following frame is already claimed by a more specific decision type.
/// </summary>
public static class TempoDecisionDetector
{
    public static IReadOnlyList<DetectedDecisionPoint> Detect(
        ReconstructedTimeline timeline, int participantId, IReadOnlySet<long> excludedTimestamps)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null)
        {
            return [];
        }

        var results = new List<DetectedDecisionPoint>();

        foreach (var monsterKill in timeline.Events.OfType<MonsterKilledEvent>())
        {
            var frameAtObjective = observer.Frames.LastOrDefault(f => f.Timestamp <= monsterKill.Timestamp && f.Position is not null);
            if (frameAtObjective?.Position is not null &&
                Geometry.Distance(frameAtObjective.Position, monsterKill.Position) <= ObjectiveContestDetector.ProximityRadiusUnits)
            {
                continue;
            }

            var nextFrame = observer.Frames
                .Where(f => f.Timestamp > monsterKill.Timestamp && f.Position is not null)
                .OrderBy(f => f.Timestamp)
                .FirstOrDefault();
            if (nextFrame is null || excludedTimestamps.Contains(nextFrame.Timestamp))
            {
                continue;
            }

            results.Add(new DetectedDecisionPoint
            {
                Type = DecisionPointType.TempoDecision,
                TimestampMs = nextFrame.Timestamp,
                ActionDescription = $"Chose how to use tempo after {monsterKill.MonsterType} was secured elsewhere",
                Details = new Dictionary<string, object?> { ["objectiveTimestamp"] = monsterKill.Timestamp, ["monsterType"] = monsterKill.MonsterType },
            });
        }

        return results;
    }
}
