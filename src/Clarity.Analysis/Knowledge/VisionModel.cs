using Clarity.Analysis.GameState.Models;

namespace Clarity.Analysis.Knowledge;

/// <summary>
/// Derives observation windows from ward events and participant frame positions, per Spec §13.2
/// ("Vision: ward placement/kill events + approximate ward radius + participant frame positions
/// in range → observation windows"). Two mechanisms, both licensed by Spec §13.1's "participant
/// in same lane/area, or ward in range":
///
/// 1. Frame proximity — an instantaneous fact valid only at the exact frame timestamp where two
///    participants' own positions are close. No interpolation between frames (Phase 7's own
///    no-fabrication constraint carries through here) — a proximity sighting never implies
///    anything about the moments before or after it.
/// 2. Ward coverage — a continuous window from placement to the ward's approximate expiry.
/// </summary>
public static class VisionModel
{
    /// <summary>
    /// Approximate ward vision radius, in Summoner's Rift map units. Real ward radius varies
    /// slightly by ward type (control/stealth/farsight ~900–1100 units); this is a single,
    /// documented MVP simplification, not per-type precision — tune here if that ever matters.
    /// </summary>
    public const int WardRadiusUnits = 1000;

    /// <summary>Proximity within which two participants' own frame positions count as direct "same lane/area" sight of each other.</summary>
    public const int ProximityRadiusUnits = 2000;

    public readonly record struct Sighting(long Timestamp, Position Position);

    public static int Distance(Position a, Position b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return (int)Math.Sqrt((dx * dx) + (dy * dy));
    }

    /// <summary>
    /// Every exact-instant sighting of <paramref name="targetSeries"/> by <paramref name="observerSeries"/>
    /// where both had a recorded frame at the same timestamp and their positions were within
    /// <paramref name="radius"/> of each other.
    /// </summary>
    public static IReadOnlyList<Sighting> FrameProximitySightings(
        ParticipantFrameSeries observerSeries, ParticipantFrameSeries targetSeries, int radius = ProximityRadiusUnits)
    {
        var targetByTimestamp = targetSeries.Frames
            .Where(f => f.Position is not null)
            .ToDictionary(f => f.Timestamp, f => f.Position!);

        var sightings = new List<Sighting>();
        foreach (var observerFrame in observerSeries.Frames)
        {
            if (observerFrame.Position is null)
            {
                continue;
            }

            if (targetByTimestamp.TryGetValue(observerFrame.Timestamp, out var targetPosition) &&
                Distance(observerFrame.Position, targetPosition) <= radius)
            {
                sightings.Add(new Sighting(observerFrame.Timestamp, targetPosition));
            }
        }

        return sightings;
    }

    /// <summary>
    /// A ward's approximate placed position — Riot's WARD_PLACED event carries no position field
    /// (verified against the real Timeline-V5 schema), so this approximates it from the creator's
    /// most recent frame at or before the placement timestamp. A documented approximation, same
    /// spirit as WardRadiusUnits — the creator may have moved slightly between that frame and the
    /// actual placement instant, but per-minute frames are the finest-grained position data Riot
    /// provides (Spec §8.2), so this is the best available signal.
    /// </summary>
    public static Position? EstimateWardPosition(ParticipantFrameSeries creatorSeries, long wardTimestamp) =>
        creatorSeries.Frames
            .Where(f => f.Timestamp <= wardTimestamp && f.Position is not null)
            .OrderByDescending(f => f.Timestamp)
            .Select(f => f.Position)
            .FirstOrDefault();
}
