using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic: Timeline-V5 has no "damage dealt without a kill" event, so a CHASE is anchored
/// to a real <see cref="ChampionKillEvent"/> the observer P participated in (killer/assist) — evidence
/// combat genuinely happened — and then requires a SURVIVING enemy (any enemy other than the kill's own
/// victim) whose frame position at the kill was within <see cref="InitialProximityUnits"/> of it (part
/// of the same skirmish, not an unrelated champion elsewhere on the map).
///
/// Decision window: starts at the kill; requires P's distance to that survivor to keep shrinking across
/// the next <see cref="PursuitFrameCount"/> observer frames (strictly decreasing at every step — "a
/// meaningful pursuit window," not one lucky frame of relative motion). Ends, and is anchored, at the
/// last of those confirmed frames — the point where continued pursuit is established, not the moment
/// combat first happened (that would just be double-reporting the kill itself).
///
/// Evidence required: the kill; a survivor within initial proximity; a strictly-decreasing distance
/// sequence spanning multiple frame intervals. Ordinary post-kill repositioning (distance not
/// monotonically shrinking, or shrinking for only one frame) does not qualify — per the spec's explicit
/// instruction, "ordinary movement during combat must not automatically become a chase."
///
/// What prevents detection: no surviving enemy near the kill; distance increases or plateaus at any
/// step; fewer than <see cref="PursuitFrameCount"/> subsequent frames available (end of game, or gaps
/// in the fixture). Only the first qualifying survivor per kill is reported, to avoid one skirmish
/// producing several near-duplicate chase candidates.
/// </summary>
public static class ChaseDetector
{
    public const int InitialProximityUnits = 2000;
    public const int PursuitFrameCount = 2;

    public static IReadOnlyList<DetectedDecisionPoint> Detect(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null)
        {
            return [];
        }

        var seriesById = timeline.ParticipantFrameSeries.ToDictionary(s => s.ParticipantId);
        var results = new List<DetectedDecisionPoint>();

        foreach (var kill in timeline.Events.OfType<ChampionKillEvent>())
        {
            var involved = kill.KillerId == observer.ParticipantId || kill.AssistingParticipantIds.Contains(observer.ParticipantId);
            if (!involved)
            {
                continue;
            }

            var observerFrameAtKill = observer.Frames.LastOrDefault(f => f.Timestamp <= kill.Timestamp && f.Position is not null);
            if (observerFrameAtKill?.Position is null)
            {
                continue;
            }

            var subsequentObserverFrames = observer.Frames
                .Where(f => f.Timestamp > kill.Timestamp && f.Position is not null)
                .OrderBy(f => f.Timestamp)
                .Take(PursuitFrameCount)
                .ToList();
            if (subsequentObserverFrames.Count < PursuitFrameCount)
            {
                continue;
            }

            foreach (var survivor in timeline.ParticipantFrameSeries.Where(s => s.TeamId != observer.TeamId && s.ParticipantId != kill.VictimId))
            {
                var survivorFrameAtKill = survivor.Frames.LastOrDefault(f => f.Timestamp <= kill.Timestamp && f.Position is not null);
                if (survivorFrameAtKill?.Position is null ||
                    Geometry.Distance(observerFrameAtKill.Position, survivorFrameAtKill.Position) > InitialProximityUnits)
                {
                    continue;
                }

                var distances = new List<int> { Geometry.Distance(observerFrameAtKill.Position, survivorFrameAtKill.Position) };
                var hasFullTrail = true;
                foreach (var obsFrame in subsequentObserverFrames)
                {
                    var survivorFrame = survivor.Frames.LastOrDefault(f => f.Timestamp <= obsFrame.Timestamp && f.Position is not null);
                    if (survivorFrame?.Position is null)
                    {
                        hasFullTrail = false;
                        break;
                    }

                    distances.Add(Geometry.Distance(obsFrame.Position!, survivorFrame.Position));
                }

                if (!hasFullTrail || !IsStrictlyDecreasing(distances))
                {
                    continue;
                }

                var victimName = seriesById.TryGetValue(kill.VictimId, out var v) ? v.ChampionName : "an enemy";
                var lastFrame = subsequentObserverFrames[^1];

                results.Add(new DetectedDecisionPoint
                {
                    Type = DecisionPointType.Chase,
                    TimestampMs = lastFrame.Timestamp,
                    ActionDescription = $"Chased {survivor.ChampionName} after the kill on {victimName}",
                    RelatedEnemyParticipantId = survivor.ParticipantId,
                    Details = new Dictionary<string, object?>
                    {
                        ["killEventTimestamp"] = kill.Timestamp,
                        ["startDistance"] = distances[0],
                        ["endDistance"] = distances[^1],
                    },
                });
                break;
            }
        }

        return results;
    }

    private static bool IsStrictlyDecreasing(IReadOnlyList<int> distances)
    {
        for (var i = 1; i < distances.Count; i++)
        {
            if (distances[i] >= distances[i - 1])
            {
                return false;
            }
        }

        return true;
    }
}
