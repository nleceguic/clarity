using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic (Spec §14.1 does not pin this down — documented here for review). A
/// COUNTERGANK requires evidence of TWO correlated kills, not one:
///
/// 1. Decision window starts at an "initiating" <see cref="ChampionKillEvent"/> where the ENEMY
///    jungler (the opposing team's <c>TeamPosition == "JUNGLE"</c> participant) is the killer or an
///    assist, and the victim is on the observer's own team — ground-truth evidence the enemy jungler
///    just engaged against the observer's side (Spec's own description: "evidence of an
///    enemy-initiated or enemy-jungler-assisted engagement").
/// 2. Candidate condition: within <see cref="ResponseWindowMs"/> of that initiating kill, a SECOND
///    ("retaliation") kill occurs where the observer (jungle role) is killer or assist, the victim is
///    a non-jungle enemy (counter-punishing the lane, not a separate jungle skirmish — jungle-vs-
///    jungle stays excluded, same as <see cref="GankDetector"/>), and the observer's frame at-or-before
///    the retaliation kill is within <see cref="ProximityRadiusUnits"/> of the initiating kill's
///    position (the observer actually arrived at the same fight, not a coincidental unrelated kill
///    elsewhere on the map).
/// 3. Decision window ends at the retaliation kill — that is also the anchor timestamp (observer's
///    frame at-or-before it), matching <see cref="GankDetector"/>'s "moment of commitment" convention.
/// 4. Evidence required: both kills must exist, on the correct sides, correlated by proximity and time
///    — a single kill is never enough (that would just be a Gank).
/// 5. What prevents detection: no qualifying initiating kill in the window; the observer's arrival is
///    too far from where the initiating kill happened; the retaliation victim is the enemy jungler
///    (excluded — jungle-vs-jungle is out of this session's detected scope, same exclusion as Gank).
///
/// Non-duplication with Gank (explicitly required by this phase): a retaliation kill that satisfies
/// this pattern is EXCLUDED from <see cref="GankDetector"/>'s output (see that class) — a kill is
/// classified as exactly one of Gank or Countergank, never both, since they are two different labels
/// for the same single action (was this jungler-involved kill unprompted, or a response to the
/// enemy's own aggression). Countergank co-occurring with Dive/Chase for the *same* kill is, by
/// contrast, deliberately allowed — those describe what happened next, not a relabeling of this choice.
/// </summary>
public static class CountergankDetector
{
    public const long ResponseWindowMs = 45_000;
    public const int ProximityRadiusUnits = 2500;

    public static IReadOnlyList<DetectedDecisionPoint> Detect(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null || !string.Equals(observer.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var seriesById = timeline.ParticipantFrameSeries.ToDictionary(s => s.ParticipantId);
        var kills = timeline.Events.OfType<ChampionKillEvent>().ToList();
        var results = new List<DetectedDecisionPoint>();

        foreach (var retaliation in kills)
        {
            var involved = retaliation.KillerId == observer.ParticipantId || retaliation.AssistingParticipantIds.Contains(observer.ParticipantId);
            if (!involved || !seriesById.TryGetValue(retaliation.VictimId, out var victim) || victim.TeamId == observer.TeamId)
            {
                continue;
            }

            if (string.Equals(victim.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase))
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
                    ["killEventTimestamp"] = retaliation.Timestamp,
                    ["initiatingKillTimestamp"] = initiating!.Timestamp,
                    ["allyCount"] = allyCount,
                },
            });
        }

        return results;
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

            if (!seriesById.TryGetValue(candidate.KillerId, out var killerSeries))
            {
                return false;
            }

            var enemyJunglerInvolved =
                (string.Equals(killerSeries.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase) && killerSeries.TeamId != observer.TeamId) ||
                candidate.AssistingParticipantIds.Any(id =>
                    seriesById.TryGetValue(id, out var assistSeries) &&
                    assistSeries.TeamId != observer.TeamId &&
                    string.Equals(assistSeries.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase));

            if (!enemyJunglerInvolved || !seriesById.TryGetValue(candidate.VictimId, out var candidateVictim) || candidateVictim.TeamId != observer.TeamId)
            {
                return false;
            }

            return Geometry.Distance(observerFrame.Position, candidate.Position) <= ProximityRadiusUnits;
        });

        return initiating is not null;
    }
}
