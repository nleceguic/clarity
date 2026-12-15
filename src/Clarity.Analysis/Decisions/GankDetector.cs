using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic (Spec §14.1 does not pin this down algorithmically — this is Clarity's own
/// operational definition, documented here for review):
///
/// A GANK candidate is: the jungle-role participant P (<c>P.TeamPosition == "JUNGLE"</c>) is the
/// killer of, or an assist on, a <see cref="ChampionKillEvent"/> whose victim is a non-jungle enemy
/// (<c>victim.TeamPosition != "JUNGLE"</c>), AND P's own most-recent frame position at-or-before the
/// kill is within <see cref="ProximityRadiusUnits"/> of the victim's most-recent frame position
/// at-or-before the kill.
///
/// Why this shape: Timeline-V5 gives per-minute frames, not continuous position (Spec §8.2) — there
/// is no discrete signal for "P moved into the lane's vicinity." Frame-level proximity at the moment
/// combat resolved is the closest available proxy, and requiring P to be a direct participant in the
/// kill (rather than merely "was nearby") avoids flagging every incidental jungle pass-through as a
/// gank. Jungle-vs-jungle kills are excluded deliberately — that is an invade/counterjungle skirmish,
/// a different decision type, not detected this session.
///
/// The decision's anchor timestamp is P's last frame at-or-before the kill — approximating "the
/// moment the gank was already committed" rather than the kill's own resolution instant, since the
/// actual commit moment (when P started moving toward the lane) falls between frames and cannot be
/// observed directly.
///
/// Phase 9b non-duplication: a kill that also carries evidence of a preceding enemy-jungler-involved
/// engagement against the observer's own team (see <see cref="CountergankDetector"/>) is classified
/// as a Countergank instead — that is a more specific, more informative label for the exact same
/// action, so it is excluded here rather than reported as both.
/// </summary>
public static class GankDetector
{
    public const int ProximityRadiusUnits = 2000;

    public static IReadOnlyList<DetectedDecisionPoint> Detect(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null || !string.Equals(observer.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var seriesById = timeline.ParticipantFrameSeries.ToDictionary(s => s.ParticipantId);
        var allKills = timeline.Events.OfType<ChampionKillEvent>().ToList();
        var results = new List<DetectedDecisionPoint>();

        foreach (var kill in allKills)
        {
            var involved = kill.KillerId == observer.ParticipantId || kill.AssistingParticipantIds.Contains(observer.ParticipantId);
            if (!involved)
            {
                continue;
            }

            if (!seriesById.TryGetValue(kill.VictimId, out var victim) || victim.TeamId == observer.TeamId)
            {
                continue;
            }

            if (string.Equals(victim.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (CountergankDetector.TryFindInitiatingEnemyKill(observer, allKills, seriesById, kill, out _))
            {
                continue;
            }

            var observerFrame = observer.Frames.LastOrDefault(f => f.Timestamp <= kill.Timestamp && f.Position is not null);
            var victimFrame = victim.Frames.LastOrDefault(f => f.Timestamp <= kill.Timestamp && f.Position is not null);
            if (observerFrame?.Position is null || victimFrame?.Position is null)
            {
                continue;
            }

            if (Geometry.Distance(observerFrame.Position, victimFrame.Position) > ProximityRadiusUnits)
            {
                continue;
            }

            var allyCount = AlliesNear(timeline, observer, observerFrame.Timestamp, victimFrame.Position);

            results.Add(new DetectedDecisionPoint
            {
                Type = DecisionPointType.Gank,
                TimestampMs = observerFrame.Timestamp,
                ActionDescription = $"Ganked {victim.ChampionName} ({victim.TeamPosition})",
                RelatedEnemyParticipantId = victim.ParticipantId,
                Details = new Dictionary<string, object?>
                {
                    ["killEventTimestamp"] = kill.Timestamp,
                    ["victimTeamPosition"] = victim.TeamPosition,
                    ["allyCount"] = allyCount,
                },
            });
        }

        return results;
    }

    /// <summary>
    /// The observer plus every teammate whose frame at <paramref name="anchorTimestamp"/> is within
    /// <see cref="ProximityRadiusUnits"/> of the target. Read from positions at the moment of commitment,
    /// not from the kill's killer/assist list: who got credit for a kill is part of the outcome, and a
    /// gank without a kill has no such list at all. A teammate with no position in that frame is not counted.
    /// </summary>
    internal static int AlliesNear(ReconstructedTimeline timeline, ParticipantFrameSeries observer, long anchorTimestamp, Position target)
    {
        var count = 1;
        foreach (var teammate in timeline.ParticipantFrameSeries.Where(s => s.TeamId == observer.TeamId && s.ParticipantId != observer.ParticipantId))
        {
            var frame = teammate.Frames.FirstOrDefault(f => f.Timestamp == anchorTimestamp && f.Position is not null);
            if (frame?.Position is not null && Geometry.Distance(frame.Position, target) <= ProximityRadiusUnits)
            {
                count++;
            }
        }

        return count;
    }
}
