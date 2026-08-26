using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic: a RECALL candidate is an <see cref="ItemPurchasedEvent"/> for the observer P
/// that was NOT preceded, within <see cref="RecallDeathExclusionWindowMs"/>, by P being the victim of
/// a <see cref="ChampionKillEvent"/>. Items can only be bought at the shop (base), so a purchase is a
/// reliable proxy for "P was at base" — Timeline-V5 has no discrete "recall started" event (the same
/// gap Phase 8 found for summoner-spell casts: the API exposes the downstream at-base action, not the
/// decision moment itself). The death-exclusion window filters out forced respawn-then-shop trips,
/// which are not a voluntary "recall" decision at all.
///
/// Ambiguity resolved (Spec §14.1 lists Recall and Reset as separate decision types without defining
/// the distinction — see <see cref="ResetDetector"/> for the jungle-specific sibling of this same
/// underlying signal, and the Phase 9a completion notes for the full reasoning): a base visit that
/// immediately follows a completed jungle-clear segment is classified as Reset instead, never both —
/// this method defers to <see cref="ResetDetector.IsJungleClearReset"/> to keep the two mutually
/// exclusive for the same purchase event.
/// </summary>
public static class RecallDetector
{
    public const long RecallDeathExclusionWindowMs = 15_000;

    public static IReadOnlyList<DetectedDecisionPoint> Detect(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null)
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
            if (WasForcedByDeath(recentDeaths, purchase.Timestamp))
            {
                continue;
            }

            if (ResetDetector.IsJungleClearReset(observer, purchase.Timestamp))
            {
                continue;
            }

            results.Add(new DetectedDecisionPoint
            {
                Type = DecisionPointType.Recall,
                TimestampMs = purchase.Timestamp,
                ActionDescription = "Recalled to base",
                Details = new Dictionary<string, object?> { ["itemId"] = purchase.ItemId },
            });
        }

        return results;
    }

    public static bool WasForcedByDeath(IReadOnlyList<long> deathTimestamps, long purchaseTimestamp) =>
        deathTimestamps.Any(deathTs => deathTs <= purchaseTimestamp && purchaseTimestamp - deathTs <= RecallDeathExclusionWindowMs);
}
