using Clarity.Analysis.GameState.Models;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Which lane corridor a map position is in, or null when it is in no lane (jungle, river, pits,
/// bases). Riot exposes no lane geometry, so the corridors are approximated on Summoner's Rift's
/// ~14800-unit coordinate space:
/// - TOP: the left edge (<c>x ≤ EdgeBandUnits</c>, above the blue base) and the top edge
///   (<c>y ≥ MapSize - EdgeBandUnits</c>, left of the red base).
/// - BOT: the mirror image, along the bottom and right edges.
/// - MID: the bottom-left to top-right diagonal (<c>|x - y| ≤ MidBandHalfWidthUnits</c>) between
///   the two bases.
///
/// Gank detection uses this instead of <see cref="Knowledge.RegionClassifier"/>, whose bands split
/// the map into halves and cannot tell a lane from the jungle next to it.
/// </summary>
public static class LaneRegionClassifier
{
    public const string Top = "TOP";
    public const string Mid = "MID";
    public const string Bot = "BOT";

    public const int EdgeBandUnits = 2500;
    public const int MapSizeUnits = 14800;
    public const int BaseClearanceUnits = 5000;
    public const int MidBandHalfWidthUnits = 1500;
    public const int MidMinCoordinate = 3500;
    public const int MidMaxCoordinate = 11500;

    private const int FarEdgeStart = MapSizeUnits - EdgeBandUnits;
    private const int FarBaseClearance = MapSizeUnits - BaseClearanceUnits;

    public static string? Classify(Position position)
    {
        var (x, y) = (position.X, position.Y);

        if ((x <= EdgeBandUnits && y >= BaseClearanceUnits) || (y >= FarEdgeStart && x <= FarBaseClearance))
        {
            return Top;
        }

        if ((y <= EdgeBandUnits && x >= BaseClearanceUnits) || (x >= FarEdgeStart && y <= FarBaseClearance))
        {
            return Bot;
        }

        if (Math.Abs(x - y) <= MidBandHalfWidthUnits && x >= MidMinCoordinate && x <= MidMaxCoordinate)
        {
            return Mid;
        }

        return null;
    }
}
