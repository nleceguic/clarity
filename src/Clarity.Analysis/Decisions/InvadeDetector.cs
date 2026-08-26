using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic: the jungle-role participant P is classified as invading when, before
/// <see cref="InvadeWindowEndMs"/> (3:30 — before both teams have settled into routine jungle
/// pathing, when crossing to the enemy half is meaningfully "invasive" rather than a normal late
/// clear route), a frame places P on the opposing side of the map's base-to-base diagonal —
/// approximated as <c>X + Y</c> compared against <see cref="MapMidpointSum"/>, a documented
/// approximation of Summoner's Rift's span (the same kind of tunable simplification as Phase 8's
/// <see cref="Knowledge.RegionClassifier"/>). Team 100 (blue side, bottom-left base) invading means
/// <c>X + Y &gt; MapMidpointSum</c>; team 200 (red side, top-right base) invading means
/// <c>X + Y &lt; MapMidpointSum</c>.
///
/// Only the frame where P *enters* the enemy half is reported (not every subsequent frame spent
/// there) — the decision point is the crossing, not each minute of loitering.
///
/// This is coarse: it knows which half of the map P is standing in, not where the actual enemy camps
/// are. Documented as a tunable approximation, not a precise territorial model.
///
/// Phase 9b non-duplication: a crossing frame that also carries direct resource-taking evidence (see
/// <see cref="CounterjungleDetector"/>) is EXCLUDED here — Counterjungle is the more specific, better-
/// evidenced label for the same territorial entry, so a single crossing is reported as exactly one of
/// Invade or Counterjungle, never both.
/// </summary>
public static class InvadeDetector
{
    public const long InvadeWindowEndMs = 210_000; // 3:30
    public const int MapMidpointSum = 14_870;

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
            if (frame.Timestamp > InvadeWindowEndMs || frame.Position is null)
            {
                continue;
            }

            var sum = frame.Position.X + frame.Position.Y;
            var isInEnemyHalf = observer.TeamId == 100 ? sum > MapMidpointSum : sum < MapMidpointSum;

            if (isInEnemyHalf && !wasInEnemyHalf && !CounterjungleDetector.HasResourceEvidence(orderedFrames, i))
            {
                results.Add(new DetectedDecisionPoint
                {
                    Type = DecisionPointType.Invade,
                    TimestampMs = frame.Timestamp,
                    ActionDescription = "Invaded enemy jungle territory",
                    Details = new Dictionary<string, object?> { ["positionSum"] = sum },
                });
            }

            wasInEnemyHalf = isInEnemyHalf;
        }

        return results;
    }
}
