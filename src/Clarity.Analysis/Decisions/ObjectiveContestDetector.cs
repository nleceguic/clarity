using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic: an OBJECTIVE_CONTEST candidate is any epic-monster kill (Dragon, Rift
/// Herald, Baron Nashor, Atakhan — anything Timeline-V5 reports as <c>ELITE_MONSTER_KILL</c>, modeled
/// here as <see cref="MonsterKilledEvent"/>) where the observer P had a frame within
/// <see cref="ProximityRadiusUnits"/> of the objective's kill position at-or-before the kill
/// timestamp — regardless of which team actually secured it. Being nearby when an epic objective
/// falls is treated as "contesting" it (whether that meant fighting for it, warding it, or backing
/// off at the last moment); this session does not attempt to distinguish those finer-grained
/// sub-cases. The radius is wider than a lane skirmish's (<see cref="GankDetector.ProximityRadiusUnits"/>)
/// because objective fights are contested from a wider staging area (river entrances, brush) than a
/// two-champion lane gank.
/// </summary>
public static class ObjectiveContestDetector
{
    public const int ProximityRadiusUnits = 3000;

    public static IReadOnlyList<DetectedDecisionPoint> Detect(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null)
        {
            return [];
        }

        var results = new List<DetectedDecisionPoint>();
        foreach (var monsterKill in timeline.Events.OfType<MonsterKilledEvent>())
        {
            var observerFrame = observer.Frames.LastOrDefault(f => f.Timestamp <= monsterKill.Timestamp && f.Position is not null);
            if (observerFrame?.Position is null)
            {
                continue;
            }

            if (Geometry.Distance(observerFrame.Position, monsterKill.Position) > ProximityRadiusUnits)
            {
                continue;
            }

            results.Add(new DetectedDecisionPoint
            {
                Type = DecisionPointType.ObjectiveContest,
                TimestampMs = observerFrame.Timestamp,
                ActionDescription = $"Contested {monsterKill.MonsterType}",
                MonsterType = monsterKill.MonsterType,
                Details = new Dictionary<string, object?>
                {
                    ["securedByTeamId"] = monsterKill.KillerTeamId,
                    ["monsterSubType"] = monsterKill.MonsterSubType,
                },
            });
        }

        return results;
    }
}
