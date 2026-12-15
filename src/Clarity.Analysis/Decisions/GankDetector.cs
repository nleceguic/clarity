using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic (Spec §14.1 does not pin this down algorithmically; this is Clarity's own
/// operational definition, documented here for review). Timeline-V5 gives per-minute frames, not
/// continuous position (Spec §8.2), so every rule reads proximity at a frame boundary and anchors the
/// decision at the observer's frame at-or-before the evidence: the closest observable approximation of
/// "the moment the gank was committed". The four rules differ only in the evidence that a gank took
/// place; they share the anchor convention, the target, and the ally count, so the scorer evaluates a
/// gank identically whatever happened afterwards (Spec §14.3: decision quality is not outcome).
///
/// 1. KILL (<see cref="KillEvidence"/>, detection confidence 1.00): the jungle-role observer P is
///    killer or assist on a <see cref="ChampionKillEvent"/> whose victim is a non-jungle enemy, and P's
///    frame at-or-before the kill is within <see cref="ProximityRadiusUnits"/> of the victim's.
///    Jungle-vs-jungle kills are excluded (invade/counterjungle territory). A kill that
///    <see cref="CountergankDetector"/> explains is a Countergank, never also a Gank.
/// 2. OBSERVER DEATH (<see cref="ObserverDeathEvidence"/>, <see cref="ObserverDeathDetectionConfidence"/>):
///    P dies in a lane (<see cref="LaneRegionClassifier"/>) to a kill an enemy laner takes part in; P's
///    last frame before the death is at most <see cref="MaxAnchorFrameAgeMs"/> old and within
///    <see cref="ApproachRadiusUnits"/> of the death. Excluded when P traded (took part in a kill within
///    <see cref="TradeWindowMs"/> and <see cref="TradeRadiusUnits"/>: rule 1 already covers it) or when
///    the death follows an enemy-jungler kill on P's team (a countergank situation).
/// 3. ALLY DEATH (<see cref="AllyDeathEvidence"/>, <see cref="AllyDeathDetectionConfidence"/>): a
///    non-jungle teammate dies in a lane to enemy laners only (enemy jungler involved = the enemy's
///    gank), with no objective taken within <see cref="AllyDeathObjectiveWindowMs"/> and
///    <see cref="AllyDeathObjectiveRadiusUnits"/>, P not part of any kill around it, and P's anchor
///    frame within <see cref="ProximityRadiusUnits"/> of a laner who took part.
/// 4. PRESENCE (<see cref="PresenceEvidence"/>, <see cref="PresenceDetectionConfidence"/>): between
///    <see cref="EligibleFromMs"/> and <see cref="PresenceEligibleUntilMs"/>, a frame puts P within
///    <see cref="ProximityRadiusUnits"/> of an enemy laner standing in a lane; P's cumulative champion
///    damage rises by at least <see cref="PresenceMinDamageToChampions"/> between the surrounding frames
///    (combat happened); no kill involving P or P's team lands nearby in the window (rules 1-3 own those);
///    and P is not on its way to an objective (no elite monster taken by P, or next to P's next frame,
///    within <see cref="PresenceObjectiveLookaheadMs"/>).
///
/// Rules 2-4 apply from <see cref="EligibleFromMs"/> (leash and first clear come before). One
/// engagement yields one decision: an inferred gank is dropped when a kill-anchored gank, a
/// Countergank, Dive or Chase, or a stronger inferred gank (rule 2 over 3 over 4) sits within
/// <see cref="EngagementWindowMs"/> and <see cref="EngagementRadiusUnits"/> of it. Every rule needs
/// positions in the frames it reads; a missing position or damage value never stands in for one.
/// </summary>
public static class GankDetector
{
    public const int ProximityRadiusUnits = 2000;

    public const string KillEvidence = "Kill";
    public const string ObserverDeathEvidence = "ObserverDeath";
    public const string AllyDeathEvidence = "AllyDeath";
    public const string PresenceEvidence = "Presence";

    public const decimal ObserverDeathDetectionConfidence = 0.70m;
    public const decimal AllyDeathDetectionConfidence = 0.55m;
    public const decimal PresenceDetectionConfidence = 0.55m;

    public const long EligibleFromMs = 180_000;
    public const long PresenceEligibleUntilMs = 1_200_000;
    public const long MaxAnchorFrameAgeMs = 60_000;
    public const int ApproachRadiusUnits = 4000;
    public const long TradeWindowMs = 15_000;
    public const int TradeRadiusUnits = 3000;
    public const long AllyDeathObjectiveWindowMs = 60_000;
    public const int AllyDeathObjectiveRadiusUnits = 3000;
    public const long PresenceKillLookbackMs = 30_000;
    public const long PresenceKillLookaheadMs = 60_000;
    public const int PresenceKillRadiusUnits = 3000;
    public const long PresenceObjectiveLookaheadMs = 90_000;
    public const int PresenceMinDamageToChampions = 100;
    public const long PresenceMaxDamageSpanMs = 150_000;
    public const long EngagementWindowMs = 120_000;
    public const int EngagementRadiusUnits = 4000;

    public static IReadOnlyList<DetectedDecisionPoint> Detect(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null || !IsJungle(observer))
        {
            return [];
        }

        var seriesById = timeline.ParticipantFrameSeries.ToDictionary(s => s.ParticipantId);
        var kills = timeline.Events.OfType<ChampionKillEvent>().ToList();
        var monsters = timeline.Events.OfType<MonsterKilledEvent>().ToList();

        var killAnchored = DetectKillAnchored(timeline, observer, seriesById, kills);

        var inferred = new List<DetectedDecisionPoint>();
        inferred.AddRange(DetectObserverDeaths(timeline, observer, seriesById, kills));
        inferred.AddRange(DetectAllyDeaths(timeline, observer, seriesById, kills, monsters));
        inferred.AddRange(DetectPresence(timeline, observer, kills, monsters));

        var claimed = killAnchored
            .Concat(CountergankDetector.Detect(timeline, participantId))
            .Concat(DiveDetector.Detect(timeline, participantId))
            .Concat(ChaseDetector.Detect(timeline, participantId))
            .Select(d => d.TimestampMs)
            .ToList();

        var accepted = new List<DetectedDecisionPoint>();
        foreach (var candidate in inferred.OrderBy(EvidenceRank).ThenBy(c => c.TimestampMs))
        {
            var sameEngagement = claimed.Concat(accepted.Select(a => a.TimestampMs))
                .Any(t => SameEngagement(observer, t, candidate.TimestampMs));
            if (!sameEngagement)
            {
                accepted.Add(candidate);
            }
        }

        return killAnchored.Concat(accepted).OrderBy(c => c.TimestampMs).ToList();
    }

    private static List<DetectedDecisionPoint> DetectKillAnchored(
        ReconstructedTimeline timeline, ParticipantFrameSeries observer,
        IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById, IReadOnlyList<ChampionKillEvent> kills)
    {
        var results = new List<DetectedDecisionPoint>();

        foreach (var kill in kills)
        {
            if (!Involves(kill, observer.ParticipantId))
            {
                continue;
            }

            if (!seriesById.TryGetValue(kill.VictimId, out var victim) || victim.TeamId == observer.TeamId || IsJungle(victim))
            {
                continue;
            }

            if (CountergankDetector.TryFindInitiatingEnemyKill(observer, kills, seriesById, kill, out _))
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

            results.Add(Candidate(timeline, observer, victim, observerFrame.Timestamp, victimFrame.Position, KillEvidence, 1.00m, kill.Timestamp));
        }

        return results;
    }

    private static IEnumerable<DetectedDecisionPoint> DetectObserverDeaths(
        ReconstructedTimeline timeline, ParticipantFrameSeries observer,
        IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById, IReadOnlyList<ChampionKillEvent> kills)
    {
        foreach (var death in kills.Where(k => k.VictimId == observer.ParticipantId))
        {
            if (death.Timestamp < EligibleFromMs || LaneRegionClassifier.Classify(death.Position) is null)
            {
                continue;
            }

            var anchor = AnchorFrame(observer, death.Timestamp);
            if (anchor?.Position is null || Geometry.Distance(anchor.Position, death.Position) > ApproachRadiusUnits)
            {
                continue;
            }

            if (ObserverTookPartInKillAround(kills, observer.ParticipantId, death))
            {
                continue;
            }

            var otherKills = kills.Where(k => !ReferenceEquals(k, death)).ToList();
            if (CountergankDetector.TryFindInitiatingEnemyKill(observer, otherKills, seriesById, death, out _))
            {
                continue;
            }

            var target = NearestInvolvedEnemyLaner(observer, seriesById, death, anchor, maxDistance: null);
            if (target is null)
            {
                continue;
            }

            yield return Candidate(timeline, observer, target.Value.Series, anchor.Timestamp, target.Value.Position,
                ObserverDeathEvidence, ObserverDeathDetectionConfidence, death.Timestamp);
        }
    }

    private static IEnumerable<DetectedDecisionPoint> DetectAllyDeaths(
        ReconstructedTimeline timeline, ParticipantFrameSeries observer,
        IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById, IReadOnlyList<ChampionKillEvent> kills,
        IReadOnlyList<MonsterKilledEvent> monsters)
    {
        foreach (var death in kills)
        {
            if (!seriesById.TryGetValue(death.VictimId, out var victim) ||
                victim.TeamId != observer.TeamId || victim.ParticipantId == observer.ParticipantId || IsJungle(victim))
            {
                continue;
            }

            if (death.Timestamp < EligibleFromMs || LaneRegionClassifier.Classify(death.Position) is null)
            {
                continue;
            }

            var enemyJunglerInvolved = Participants(death).Any(id =>
                seriesById.TryGetValue(id, out var s) && s.TeamId != observer.TeamId && IsJungle(s));
            if (enemyJunglerInvolved || ObserverTookPartInKillAround(kills, observer.ParticipantId, death))
            {
                continue;
            }

            var objectiveFight = monsters.Any(m =>
                Math.Abs(m.Timestamp - death.Timestamp) <= AllyDeathObjectiveWindowMs &&
                Geometry.Distance(m.Position, death.Position) <= AllyDeathObjectiveRadiusUnits);
            if (objectiveFight)
            {
                continue;
            }

            var anchor = AnchorFrame(observer, death.Timestamp);
            if (anchor?.Position is null)
            {
                continue;
            }

            var target = NearestInvolvedEnemyLaner(observer, seriesById, death, anchor, maxDistance: ProximityRadiusUnits);
            if (target is null)
            {
                continue;
            }

            yield return Candidate(timeline, observer, target.Value.Series, anchor.Timestamp, target.Value.Position,
                AllyDeathEvidence, AllyDeathDetectionConfidence, death.Timestamp);
        }
    }

    private static IEnumerable<DetectedDecisionPoint> DetectPresence(
        ReconstructedTimeline timeline, ParticipantFrameSeries observer,
        IReadOnlyList<ChampionKillEvent> kills, IReadOnlyList<MonsterKilledEvent> monsters)
    {
        var frames = observer.Frames.OrderBy(f => f.Timestamp).ToList();
        var teamOf = timeline.ParticipantFrameSeries.ToDictionary(s => s.ParticipantId, s => s.TeamId);

        for (var i = 1; i < frames.Count - 1; i++)
        {
            var frame = frames[i];
            if (frame.Position is null || frame.Timestamp < EligibleFromMs || frame.Timestamp > PresenceEligibleUntilMs)
            {
                continue;
            }

            var target = timeline.ParticipantFrameSeries
                .Where(s => s.TeamId != observer.TeamId && !IsJungle(s))
                .Select(s => (Series: s, Frame: s.Frames.FirstOrDefault(f => f.Timestamp == frame.Timestamp && f.Position is not null)))
                .Where(t => t.Frame?.Position is not null && LaneRegionClassifier.Classify(t.Frame.Position) is not null)
                .Select(t => (t.Series, Position: t.Frame!.Position!, Distance: Geometry.Distance(frame.Position, t.Frame.Position!)))
                .Where(t => t.Distance <= ProximityRadiusUnits)
                .OrderBy(t => t.Distance)
                .FirstOrDefault();
            if (target.Series is null)
            {
                continue;
            }

            var ownedByAnotherRule = kills.Any(k =>
                k.Timestamp >= frame.Timestamp - PresenceKillLookbackMs &&
                k.Timestamp <= frame.Timestamp + PresenceKillLookaheadMs &&
                Geometry.Distance(k.Position, target.Position) <= PresenceKillRadiusUnits &&
                (Involves(k, observer.ParticipantId) || k.VictimId == observer.ParticipantId ||
                 (teamOf.TryGetValue(k.VictimId, out var victimTeam) && victimTeam == observer.TeamId)));
            if (ownedByAnotherRule)
            {
                continue;
            }

            var nextPosition = frames.Skip(i + 1).FirstOrDefault(f => f.Position is not null)?.Position;
            var headingToObjective = monsters.Any(m =>
                m.Timestamp >= frame.Timestamp &&
                m.Timestamp <= frame.Timestamp + PresenceObjectiveLookaheadMs &&
                (m.KillerId == observer.ParticipantId ||
                 (nextPosition is not null && Geometry.Distance(nextPosition, m.Position) <= ObjectiveContestDetector.ProximityRadiusUnits)));
            if (headingToObjective)
            {
                continue;
            }

            var before = frames[i - 1];
            var after = frames[i + 1];
            if (before.TotalDamageDoneToChampions is not int damageBefore ||
                after.TotalDamageDoneToChampions is not int damageAfter ||
                after.Timestamp - before.Timestamp > PresenceMaxDamageSpanMs ||
                damageAfter - damageBefore < PresenceMinDamageToChampions)
            {
                continue;
            }

            yield return Candidate(timeline, observer, target.Series, frame.Timestamp, target.Position,
                PresenceEvidence, PresenceDetectionConfidence, evidenceTimestamp: null);
        }
    }

    private static DetectedDecisionPoint Candidate(
        ReconstructedTimeline timeline, ParticipantFrameSeries observer, ParticipantFrameSeries target, long anchorTimestamp,
        Position targetPosition, string evidence, decimal detectionConfidence, long? evidenceTimestamp) => new()
        {
            Type = DecisionPointType.Gank,
            TimestampMs = anchorTimestamp,
            ActionDescription = $"Ganked {target.ChampionName} ({target.TeamPosition})",
            RelatedEnemyParticipantId = target.ParticipantId,
            DetectionConfidence = detectionConfidence,
            Details = new Dictionary<string, object?>
            {
                ["gankEvidence"] = evidence,
                ["killEventTimestamp"] = evidenceTimestamp,
                ["victimTeamPosition"] = target.TeamPosition,
                ["allyCount"] = AlliesNear(timeline, observer, anchorTimestamp, targetPosition),
            },
        };

    private static (ParticipantFrameSeries Series, Position Position)? NearestInvolvedEnemyLaner(
        ParticipantFrameSeries observer, IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById,
        ChampionKillEvent kill, ParticipantFrame anchor, int? maxDistance)
    {
        var nearest = Participants(kill)
            .Where(id => id != kill.VictimId)
            .Select(id => seriesById.TryGetValue(id, out var s) ? s : null)
            .Where(s => s is not null && s.TeamId != observer.TeamId && !IsJungle(s))
            .Select(s => (Series: s!, Frame: s!.Frames.FirstOrDefault(f => f.Timestamp == anchor.Timestamp && f.Position is not null)))
            .Where(t => t.Frame?.Position is not null)
            .Select(t => (t.Series, Position: t.Frame!.Position!, Distance: Geometry.Distance(anchor.Position!, t.Frame.Position!)))
            .Where(t => maxDistance is null || t.Distance <= maxDistance)
            .OrderBy(t => t.Distance)
            .FirstOrDefault();

        return nearest.Series is null ? null : (nearest.Series, nearest.Position);
    }

    private static ParticipantFrame? AnchorFrame(ParticipantFrameSeries observer, long evidenceTimestamp)
    {
        var frame = observer.Frames.LastOrDefault(f => f.Timestamp <= evidenceTimestamp && f.Position is not null);
        return frame is not null && evidenceTimestamp - frame.Timestamp <= MaxAnchorFrameAgeMs ? frame : null;
    }

    private static bool ObserverTookPartInKillAround(IReadOnlyList<ChampionKillEvent> kills, int observerId, ChampionKillEvent around) =>
        kills.Any(k =>
            !ReferenceEquals(k, around) &&
            (Involves(k, observerId) || (k.VictimId == observerId && around.VictimId != observerId)) &&
            Math.Abs(k.Timestamp - around.Timestamp) <= TradeWindowMs &&
            Geometry.Distance(k.Position, around.Position) <= TradeRadiusUnits);

    private static bool SameEngagement(ParticipantFrameSeries observer, long claimedTimestamp, long candidateTimestamp)
    {
        if (Math.Abs(claimedTimestamp - candidateTimestamp) > EngagementWindowMs)
        {
            return false;
        }

        var claimedPosition = observer.Frames.LastOrDefault(f => f.Timestamp <= claimedTimestamp && f.Position is not null)?.Position;
        var candidatePosition = observer.Frames.LastOrDefault(f => f.Timestamp <= candidateTimestamp && f.Position is not null)?.Position;
        return claimedPosition is null || candidatePosition is null ||
            Geometry.Distance(claimedPosition, candidatePosition) <= EngagementRadiusUnits;
    }

    private static int EvidenceRank(DetectedDecisionPoint candidate) => candidate.Details?["gankEvidence"] switch
    {
        ObserverDeathEvidence => 1,
        AllyDeathEvidence => 2,
        _ => 3,
    };

    private static IEnumerable<int> Participants(ChampionKillEvent kill) => kill.AssistingParticipantIds.Append(kill.KillerId);

    private static bool Involves(ChampionKillEvent kill, int participantId) =>
        kill.KillerId == participantId || kill.AssistingParticipantIds.Contains(participantId);

    private static bool IsJungle(ParticipantFrameSeries series) =>
        string.Equals(series.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase);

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
