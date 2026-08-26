using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic: Timeline-V5 has no "entered turret range" event, so a DIVE candidate needs
/// corroborating evidence rather than raw proximity to an assumed, unmodeled turret coordinate (the
/// spec explicitly warns: "do not classify every kill near a turret as a dive"). This detector
/// requires TWO independent signals to agree:
///
/// 1. A <see cref="ChampionKillEvent"/> where the observer P is killer or assist, AND at least one
///    OTHER teammate is also killer/assist ("normally involving allied champions" — a solo kill is
///    never enough evidence of a coordinated dive).
/// 2. A <see cref="BuildingDestroyedEvent"/> for P's own team within <see cref="ProximityRadiusUnits"/>
///    of the kill's position and within <see cref="TowerEvidenceWindowMs"/> of the kill's timestamp
///    (either before or after) — real, ground-truth evidence combat actually happened at a turret,
///    since a fallen tower is the only "this was under a turret" signal Timeline data can give us.
///
/// Decision window: starts at the kill; ends at the kill (single-instant candidate, same convention as
/// Gank). Evidence required: both the multi-champion kill AND the correlated tower event — either
/// alone is explicitly insufficient (a solo kill near an assumed turret location is not enough; a
/// tower falling with no correlated kill isn't a "dive" candidate at all — it's just an objective).
///
/// What prevents detection: solo kills; kills with no BuildingDestroyedEvent nearby in time/space;
/// towers destroyed with no correlated kill.
///
/// Layering, not duplication: a kill event can legitimately be BOTH a Gank/Countergank AND a Dive —
/// diving is something that can happen AS a gank escalates under tower, not a relabeling of the same
/// single choice (see the Phase 9b completion notes for the full reasoning on this distinction versus
/// the genuine Gank/Countergank and Invade/Counterjungle exclusions).
/// </summary>
public static class DiveDetector
{
    public const int ProximityRadiusUnits = 1500;
    public const long TowerEvidenceWindowMs = 30_000;

    public static IReadOnlyList<DetectedDecisionPoint> Detect(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null)
        {
            return [];
        }

        var seriesById = timeline.ParticipantFrameSeries.ToDictionary(s => s.ParticipantId);
        var towerFalls = timeline.Events.OfType<BuildingDestroyedEvent>().Where(b => b.TeamId != observer.TeamId).ToList();
        var results = new List<DetectedDecisionPoint>();

        foreach (var kill in timeline.Events.OfType<ChampionKillEvent>())
        {
            var involved = kill.KillerId == observer.ParticipantId || kill.AssistingParticipantIds.Contains(observer.ParticipantId);
            if (!involved || !seriesById.TryGetValue(kill.VictimId, out var victim) || victim.TeamId == observer.TeamId)
            {
                continue;
            }

            var participants = new HashSet<int>(kill.AssistingParticipantIds) { kill.KillerId };
            var allyCount = participants.Count(id => seriesById.TryGetValue(id, out var s) && s.TeamId == observer.TeamId);
            if (allyCount < 2)
            {
                continue;
            }

            var correlatedTower = towerFalls.FirstOrDefault(tower =>
                Math.Abs(tower.Timestamp - kill.Timestamp) <= TowerEvidenceWindowMs &&
                Geometry.Distance(tower.Position, kill.Position) <= ProximityRadiusUnits);
            if (correlatedTower is null)
            {
                continue;
            }

            var observerFrame = observer.Frames.LastOrDefault(f => f.Timestamp <= kill.Timestamp && f.Position is not null);
            if (observerFrame?.Position is null)
            {
                continue;
            }

            results.Add(new DetectedDecisionPoint
            {
                Type = DecisionPointType.Dive,
                TimestampMs = observerFrame.Timestamp,
                ActionDescription = $"Dove under tower onto {victim.ChampionName}",
                RelatedEnemyParticipantId = victim.ParticipantId,
                Details = new Dictionary<string, object?>
                {
                    ["killEventTimestamp"] = kill.Timestamp,
                    ["towerEventTimestamp"] = correlatedTower.Timestamp,
                    ["allyCount"] = allyCount,
                },
            });
        }

        return results;
    }
}
