using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic (see <see cref="RecallDetector"/> for the shared base-visit signal and the
/// full reasoning for why the two types are split this way): a RESET candidate is the jungle-role
/// participant's own base visit (same "item purchase minus death exclusion" signal as
/// <see cref="RecallDetector"/>) that immediately follows a completed jungle-clear segment —
/// operationalized as: the participant's <c>JungleMinionsKilled</c> count increased between the two
/// frames immediately preceding the purchase. This distinguishes the canonical jungle "should I reset
/// now, after this clear, or push on" decision from a generic mid-rotation base visit (which stays
/// classified as Recall). Reset and Recall are mutually exclusive for the same purchase event — a
/// jungle clear immediately before basing always wins.
/// </summary>
public static class ResetDetector
{
    public static IReadOnlyList<DetectedDecisionPoint> Detect(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null || !string.Equals(observer.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var recentDeaths = timeline.Events.OfType<ChampionKillEvent>()
            .Where(k => k.VictimId == participantId)
            .Select(k => k.Timestamp)
            .ToList();

        var results = new List<DetectedDecisionPoint>();
        foreach (var purchase in timeline.Events.OfType<ItemPurchasedEvent>().Where(p => p.ParticipantId == participantId))
        {
            if (RecallDetector.WasForcedByDeath(recentDeaths, purchase.Timestamp))
            {
                continue;
            }

            if (!IsJungleClearReset(observer, purchase.Timestamp))
            {
                continue;
            }

            results.Add(new DetectedDecisionPoint
            {
                Type = DecisionPointType.Reset,
                TimestampMs = purchase.Timestamp,
                ActionDescription = "Reset after jungle clear",
                Details = new Dictionary<string, object?> { ["itemId"] = purchase.ItemId },
            });
        }

        return results;
    }

    public static bool IsJungleClearReset(ParticipantFrameSeries observer, long purchaseTimestamp)
    {
        var framesAtOrBefore = observer.Frames.Where(f => f.Timestamp <= purchaseTimestamp).OrderBy(f => f.Timestamp).ToList();
        if (framesAtOrBefore.Count < 2)
        {
            return false;
        }

        var last = framesAtOrBefore[^1];
        var previous = framesAtOrBefore[^2];
        return last.JungleMinionsKilled > previous.JungleMinionsKilled;
    }
}
