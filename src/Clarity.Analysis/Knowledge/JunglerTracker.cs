using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;
using Clarity.Domain.Knowledge;

namespace Clarity.Analysis.Knowledge;

/// <summary>
/// REQ-KNOWLEDGE-002: tracks the enemy jungler's LAST_KNOWN position, decaying into "last seen N
/// seconds ago at position X" as vision windows close (Spec §13.3's worked example is exactly
/// this: "Enemy Jungler: last seen top lane 18s ago").
/// </summary>
public static class JunglerTracker
{
    public const string PositionSubject = KnowledgeSubjects.EnemyJunglerPosition;

    public readonly record struct PositionKnowledge(KnowledgeState State, string? Region, long? LastSeenTimestamp, long? SecondsAgo);

    /// <summary>
    /// What <paramref name="observerSeries"/> knew about <paramref name="junglerSeries"/>'s
    /// position at <paramref name="queryTimestamp"/>. Explicitly resets at the jungler's most
    /// recent death at-or-before the query time — a sighting from before that death is discarded,
    /// since inferring pathing from a dead champion's last position is meaningless; tracking only
    /// resumes from a real sighting after they respawn.
    /// </summary>
    public static PositionKnowledge DeterminePositionAt(
        ParticipantFrameSeries observerSeries,
        ParticipantFrameSeries junglerSeries,
        IReadOnlyList<NormalizedGameEvent> events,
        long queryTimestamp)
    {
        var lastDeathTimestamp = events
            .OfType<ChampionKillEvent>()
            .Where(e => e.VictimId == junglerSeries.ParticipantId && e.Timestamp <= queryTimestamp)
            .Select(e => (long?)e.Timestamp)
            .DefaultIfEmpty(null)
            .Max();

        var sightings = VisionModel.FrameProximitySightings(observerSeries, junglerSeries)
            .Where(s => s.Timestamp <= queryTimestamp && (lastDeathTimestamp is null || s.Timestamp > lastDeathTimestamp))
            .OrderBy(s => s.Timestamp)
            .ToList();

        if (sightings.Count == 0)
        {
            return new PositionKnowledge(KnowledgeState.Unknown, null, null, null);
        }

        var mostRecent = sightings[^1];
        var region = RegionClassifier.Classify(mostRecent.Position);

        if (mostRecent.Timestamp == queryTimestamp)
        {
            return new PositionKnowledge(KnowledgeState.Observed, region, mostRecent.Timestamp, 0);
        }

        var secondsAgo = (queryTimestamp - mostRecent.Timestamp) / 1000;
        return new PositionKnowledge(KnowledgeState.LastKnown, region, mostRecent.Timestamp, secondsAgo);
    }
}
