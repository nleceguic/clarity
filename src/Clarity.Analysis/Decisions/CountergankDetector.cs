using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic (Spec §14.1 does not pin this down — documented here for review). A
/// COUNTERGANK is the jungle-role observer P answering an engagement the ENEMY jungler started against
/// P's side. Every rule starts from the same "initiating" <see cref="ChampionKillEvent"/>: the enemy
/// jungler (the opposing team's <c>TeamPosition == "JUNGLE"</c> participant) is killer or assist and
/// the victim is P's teammate. The rules differ only in the evidence that P answered, so the scorer
/// evaluates a countergank the same way whatever happened afterwards (Spec §14.3: decision quality is
/// not outcome).
///
/// 1. KILL (<see cref="KillEvidence"/>, detection confidence 1.00): within <see cref="ResponseWindowMs"/>
///    of the initiating kill, P is killer or assist on a "retaliation" kill of a non-jungle enemy, and
///    P's frame at-or-before the retaliation is within <see cref="ProximityRadiusUnits"/> of the
///    initiating kill. Anchored at that frame; the target is the retaliation victim. Jungle-vs-jungle
///    retaliation stays excluded, same as <see cref="GankDetector"/>.
/// 2. OBSERVER DEATH (<see cref="ObserverDeathEvidence"/>, <see cref="ObserverDeathDetectionConfidence"/>):
///    P dies within <see cref="ResponseWindowMs"/> of the initiating kill, P's last frame before the
///    death is at most <see cref="MaxAnchorFrameAgeMs"/> old and within <see cref="ProximityRadiusUnits"/>
///    of the initiating kill. Anchored at that frame; the target is the enemy jungler.
/// 3. PRESENCE (<see cref="PresenceEvidence"/>, <see cref="PresenceDetectionConfidence"/>): P's frame at
///    or before the initiating kill is farther than <see cref="ProximityRadiusUnits"/> from it (P was not
///    already in the fight), P's first frame after it, at most <see cref="PresenceArrivalWindowMs"/>
///    later, is within <see cref="ProximityRadiusUnits"/> (P came), and P's cumulative champion damage
///    rose by at least <see cref="PresenceMinDamageToChampions"/> between the two (P fought). Anchored
///    at the arrival frame; the target is the enemy jungler.
///
/// One engagement yields one decision: rule 2 and 3 candidates are dropped when a stronger one (rule 1
/// over 2 over 3) sits within <see cref="GankDetector.EngagementWindowMs"/> and
/// <see cref="GankDetector.EngagementRadiusUnits"/>. Every rule needs the positions (and, for rule 3,
/// the damage values) it reads; a missing value never stands in for one.
///
/// Non-duplication with Gank: a kill that satisfies rule 1 is excluded from <see cref="GankDetector"/>'s
/// kill rule, and an observer death that satisfies rule 2 from its observer-death rule (both through
/// <see cref="TryFindInitiatingEnemyKill"/>). Inferred ganks are also dropped next to any countergank.
/// Countergank co-occurring with Dive/Chase for the *same* kill is deliberately allowed — those
/// describe what happened next, not a relabeling of this choice.
/// </summary>
public static class CountergankDetector
{
    public const long ResponseWindowMs = 45_000;
    public const int ProximityRadiusUnits = 2500;

    public const string KillEvidence = "Kill";
    public const string ObserverDeathEvidence = "ObserverDeath";
    public const string PresenceEvidence = "Presence";

    public const decimal ObserverDeathDetectionConfidence = GankDetector.ObserverDeathDetectionConfidence;
    public const decimal PresenceDetectionConfidence = GankDetector.PresenceDetectionConfidence;

    public const long MaxAnchorFrameAgeMs = GankDetector.MaxAnchorFrameAgeMs;
    public const long PresenceArrivalWindowMs = 60_000;
    public const int PresenceMinDamageToChampions = GankDetector.PresenceMinDamageToChampions;

    public static IReadOnlyList<DetectedDecisionPoint> Detect(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null || !IsJungle(observer))
        {
            return [];
        }

        var seriesById = timeline.ParticipantFrameSeries.ToDictionary(s => s.ParticipantId);
        var kills = timeline.Events.OfType<ChampionKillEvent>().ToList();
        var enemyJungler = timeline.ParticipantFrameSeries.FirstOrDefault(s => s.TeamId != observer.TeamId && IsJungle(s));

        var retaliations = DetectRetaliations(observer, seriesById, kills);

        var inferred = new List<DetectedDecisionPoint>();
        if (enemyJungler is not null)
        {
            inferred.AddRange(DetectObserverDeaths(observer, enemyJungler, seriesById, kills));
            inferred.AddRange(DetectPresence(observer, enemyJungler, seriesById, kills));
        }

        var accepted = new List<DetectedDecisionPoint>();
        foreach (var candidate in inferred.OrderBy(c => c.Details?["countergankEvidence"] as string == ObserverDeathEvidence ? 1 : 2).ThenBy(c => c.TimestampMs))
        {
            var sameEngagement = retaliations.Concat(accepted).Any(d => SameEngagement(observer, d.TimestampMs, candidate.TimestampMs));
            if (!sameEngagement)
            {
                accepted.Add(candidate);
            }
        }

        return retaliations.Concat(accepted).OrderBy(c => c.TimestampMs).ToList();
    }

    private static List<DetectedDecisionPoint> DetectRetaliations(
        ParticipantFrameSeries observer, IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById, IReadOnlyList<ChampionKillEvent> kills)
    {
        var results = new List<DetectedDecisionPoint>();

        foreach (var retaliation in kills)
        {
            var involved = retaliation.KillerId == observer.ParticipantId || retaliation.AssistingParticipantIds.Contains(observer.ParticipantId);
            if (!involved || !seriesById.TryGetValue(retaliation.VictimId, out var victim) || victim.TeamId == observer.TeamId)
            {
                continue;
            }

            if (IsJungle(victim))
            {
                continue;
            }

            if (!TryFindInitiatingEnemyKill(observer, kills, seriesById, retaliation, out var initiating))
            {
                continue;
            }

            var observerFrame = observer.Frames.LastOrDefault(f => f.Timestamp <= retaliation.Timestamp && f.Position is not null);
            if (observerFrame?.Position is null)
            {
                continue;
            }

            var allyCount = new HashSet<int>(retaliation.AssistingParticipantIds) { retaliation.KillerId }
                .Count(id => seriesById.TryGetValue(id, out var s) && s.TeamId == observer.TeamId);

            results.Add(new DetectedDecisionPoint
            {
                Type = DecisionPointType.Countergank,
                TimestampMs = observerFrame.Timestamp,
                ActionDescription = $"Counterganked to punish enemy jungler's engagement on {victim.ChampionName}",
                RelatedEnemyParticipantId = victim.ParticipantId,
                Details = new Dictionary<string, object?>
                {
                    ["countergankEvidence"] = KillEvidence,
                    ["killEventTimestamp"] = retaliation.Timestamp,
                    ["initiatingKillTimestamp"] = initiating!.Timestamp,
                    ["allyCount"] = allyCount,
                },
            });
        }

        return results;
    }

    private static IEnumerable<DetectedDecisionPoint> DetectObserverDeaths(
        ParticipantFrameSeries observer, ParticipantFrameSeries enemyJungler,
        IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById, IReadOnlyList<ChampionKillEvent> kills)
    {
        foreach (var death in kills.Where(k => k.VictimId == observer.ParticipantId))
        {
            var otherKills = kills.Where(k => !ReferenceEquals(k, death)).ToList();
            if (!TryFindInitiatingEnemyKill(observer, otherKills, seriesById, death, out var initiating))
            {
                continue;
            }

            var anchor = observer.Frames.LastOrDefault(f => f.Timestamp <= death.Timestamp && f.Position is not null);
            if (anchor?.Position is null || death.Timestamp - anchor.Timestamp > MaxAnchorFrameAgeMs)
            {
                continue;
            }

            yield return Inferred(observer, seriesById, enemyJungler, initiating!, anchor, ObserverDeathEvidence,
                ObserverDeathDetectionConfidence, death.Timestamp);
        }
    }

    private static IEnumerable<DetectedDecisionPoint> DetectPresence(
        ParticipantFrameSeries observer, ParticipantFrameSeries enemyJungler,
        IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById, IReadOnlyList<ChampionKillEvent> kills)
    {
        foreach (var initiating in kills.Where(k => IsInitiatingEnemyKill(observer, seriesById, k)))
        {
            var before = observer.Frames.LastOrDefault(f => f.Timestamp <= initiating.Timestamp && f.Position is not null);
            var arrival = observer.Frames.FirstOrDefault(f => f.Timestamp > initiating.Timestamp && f.Position is not null);
            if (before?.Position is null || arrival?.Position is null || arrival.Timestamp - initiating.Timestamp > PresenceArrivalWindowMs)
            {
                continue;
            }

            if (Geometry.Distance(before.Position, initiating.Position) <= ProximityRadiusUnits ||
                Geometry.Distance(arrival.Position, initiating.Position) > ProximityRadiusUnits)
            {
                continue;
            }

            if (before.TotalDamageDoneToChampions is not int damageBefore ||
                arrival.TotalDamageDoneToChampions is not int damageAfter ||
                damageAfter - damageBefore < PresenceMinDamageToChampions)
            {
                continue;
            }

            yield return Inferred(observer, seriesById, enemyJungler, initiating, arrival, PresenceEvidence,
                PresenceDetectionConfidence, evidenceTimestamp: null);
        }
    }

    private static DetectedDecisionPoint Inferred(
        ParticipantFrameSeries observer, IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById, ParticipantFrameSeries enemyJungler,
        ChampionKillEvent initiating, ParticipantFrame anchor, string evidence, decimal detectionConfidence, long? evidenceTimestamp)
    {
        var allyVictim = seriesById[initiating.VictimId];
        var allyCount = 1 + seriesById.Values.Count(s =>
            s.TeamId == observer.TeamId && s.ParticipantId != observer.ParticipantId &&
            s.Frames.FirstOrDefault(f => f.Timestamp == anchor.Timestamp && f.Position is not null) is { Position: { } p } &&
            Geometry.Distance(p, initiating.Position) <= ProximityRadiusUnits);

        return new DetectedDecisionPoint
        {
            Type = DecisionPointType.Countergank,
            TimestampMs = anchor.Timestamp,
            ActionDescription = $"Counterganked {enemyJungler.ChampionName}'s engagement on {allyVictim.ChampionName}",
            RelatedEnemyParticipantId = enemyJungler.ParticipantId,
            DetectionConfidence = detectionConfidence,
            Details = new Dictionary<string, object?>
            {
                ["countergankEvidence"] = evidence,
                ["killEventTimestamp"] = evidenceTimestamp,
                ["initiatingKillTimestamp"] = initiating.Timestamp,
                ["allyCount"] = allyCount,
            },
        };
    }

    private static bool SameEngagement(ParticipantFrameSeries observer, long claimedTimestamp, long candidateTimestamp)
    {
        if (Math.Abs(claimedTimestamp - candidateTimestamp) > GankDetector.EngagementWindowMs)
        {
            return false;
        }

        var claimedPosition = observer.Frames.LastOrDefault(f => f.Timestamp <= claimedTimestamp && f.Position is not null)?.Position;
        var candidatePosition = observer.Frames.LastOrDefault(f => f.Timestamp <= candidateTimestamp && f.Position is not null)?.Position;
        return claimedPosition is null || candidatePosition is null ||
            Geometry.Distance(claimedPosition, candidatePosition) <= GankDetector.EngagementRadiusUnits;
    }

    private static bool IsJungle(ParticipantFrameSeries series) =>
        string.Equals(series.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase);

    private static bool IsInitiatingEnemyKill(
        ParticipantFrameSeries observer, IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById, ChampionKillEvent kill)
    {
        var enemyJunglerInvolved = kill.AssistingParticipantIds.Append(kill.KillerId).Any(id =>
            seriesById.TryGetValue(id, out var s) && s.TeamId != observer.TeamId && IsJungle(s));
        return enemyJunglerInvolved &&
            seriesById.TryGetValue(kill.VictimId, out var victim) &&
            victim.TeamId == observer.TeamId && victim.ParticipantId != observer.ParticipantId;
    }

    /// <summary>
    /// Shared with <see cref="GankDetector"/> so the two detectors agree on exactly which kills count
    /// as a countergank retaliation — the mutual-exclusion mechanism described in the class doc comment.
    /// </summary>
    public static bool TryFindInitiatingEnemyKill(
        ParticipantFrameSeries observer, IReadOnlyList<ChampionKillEvent> kills,
        IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById, ChampionKillEvent retaliation, out ChampionKillEvent? initiating)
    {
        var observerFrame = observer.Frames.LastOrDefault(f => f.Timestamp <= retaliation.Timestamp && f.Position is not null);
        if (observerFrame?.Position is null)
        {
            initiating = null;
            return false;
        }

        initiating = kills.FirstOrDefault(candidate =>
        {
            if (candidate.Timestamp > retaliation.Timestamp || retaliation.Timestamp - candidate.Timestamp > ResponseWindowMs)
            {
                return false;
            }

            if (!IsInitiatingEnemyKill(observer, seriesById, candidate))
            {
                return false;
            }

            return Geometry.Distance(observerFrame.Position, candidate.Position) <= ProximityRadiusUnits;
        });

        return initiating is not null;
    }
}
