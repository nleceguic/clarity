using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic: a COUNTERJUNGLE candidate is the jungle-role participant P crossing into the
/// enemy half of the map (same <c>X + Y</c> vs <see cref="InvadeDetector.MapMidpointSum"/> approximation
/// as <see cref="InvadeDetector"/>) WITH direct evidence of resource-taking — P's own
/// <c>JungleMinionsKilled</c> counter increases between the crossing frame and the frame immediately
/// after it, meaning a camp was actually cleared while on the enemy side (per Spec's explicit
/// instruction not to classify "ordinary movement through the enemy jungle... without evidence of
/// resource-taking"). Unlike <see cref="InvadeDetector"/>, this is not restricted to the early-game
/// window — counterjungling meaningfully happens all game — but it IS restricted to the enemy jungler
/// actually being tracked as knowable-or-not at the crossing (handled by the scorer, not here); this
/// detector only asserts the ground-truth fact that a resource was taken on the enemy side.
///
/// Decision window: starts at the frame P is first observed in the enemy half AND that pair of frames
/// shows a JungleMinionsKilled increase; ends at that same frame (single-instant candidate, mirroring
/// Invade's "report the crossing, not the loitering").
///
/// Evidence required: (a) presence in the enemy half, (b) a JungleMinionsKilled increase across the
/// crossing frame pair specifically — not just "some clear happened somewhere in the game."
///
/// What prevents detection: no increase (pure territorial pass-through with no camp taken — stays
/// ordinary movement, not reported at all); non-jungle observer.
///
/// Phase 9b non-duplication: a crossing frame that satisfies this fuller evidence requirement is
/// EXCLUDED from <see cref="InvadeDetector"/>'s output (see that class) — Counterjungle is a more
/// specific, better-evidenced label for the same crossing, so a single territorial entry is reported
/// as exactly one of Invade or Counterjungle, never both.
/// </summary>
public static class CounterjungleDetector
{
    /// <summary>
    /// A JungleMinionsKilled increase only counts as evidence for the crossing at <c>index</c> if it
    /// shows up in the very next frame — bounded to roughly one Timeline frame interval so a clear
    /// that happened many minutes later (after the participant left and resumed a normal route) isn't
    /// mistakenly attributed to this crossing.
    /// </summary>
    public const long ResourceEvidenceWindowMs = 120_000;

    public static IReadOnlyList<DetectedDecisionPoint> Detect(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null || !string.Equals(observer.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var results = new List<DetectedDecisionPoint>();
        var orderedFrames = observer.Frames.OrderBy(f => f.Timestamp).ToList();
        var wasInEnemyHalf = false;

        for (var i = 0; i < orderedFrames.Count; i++)
        {
            var frame = orderedFrames[i];
            if (frame.Position is null)
            {
                continue;
            }

            var isInEnemyHalf = IsInEnemyHalf(observer.TeamId, frame.Position);

            if (isInEnemyHalf && !wasInEnemyHalf && HasResourceEvidence(orderedFrames, i))
            {
                results.Add(new DetectedDecisionPoint
                {
                    Type = DecisionPointType.Counterjungle,
                    TimestampMs = frame.Timestamp,
                    ActionDescription = "Counterjungled enemy jungle camps",
                    Details = new Dictionary<string, object?> { ["positionSum"] = frame.Position.X + frame.Position.Y },
                });
            }

            wasInEnemyHalf = isInEnemyHalf;
        }

        return results;
    }

    /// <summary>Shared with <see cref="InvadeDetector"/> so both agree on which crossings count as "the enemy half."</summary>
    public static bool IsInEnemyHalf(int teamId, Position position)
    {
        var sum = position.X + position.Y;
        return teamId == 100 ? sum > InvadeDetector.MapMidpointSum : sum < InvadeDetector.MapMidpointSum;
    }

    /// <summary>True when the frame at <paramref name="index"/> is immediately followed by a JungleMinionsKilled increase — evidence a camp was taken right after this crossing.</summary>
    public static bool HasResourceEvidence(IReadOnlyList<ParticipantFrame> orderedFrames, int index)
    {
        if (index + 1 >= orderedFrames.Count)
        {
            return false;
        }

        var next = orderedFrames[index + 1];
        var current = orderedFrames[index];
        return next.Timestamp - current.Timestamp <= ResourceEvidenceWindowMs && next.JungleMinionsKilled > current.JungleMinionsKilled;
    }
}
