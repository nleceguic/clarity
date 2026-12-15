using Clarity.Analysis.GameState.Models;

namespace Clarity.Analysis.Knowledge;

/// <summary>
/// Approximate Summoner's Rift area classifier for "which general area" framing (e.g. Spec §13.3's
/// worked example: "last seen top lane"). Riot's API exposes no named-zone data, so the areas are
/// approximated on the map's ~14800-unit coordinate space:
/// - BASE: either base corner (both coordinates below <see cref="BlueBaseMaxCoordinate"/>, or both
///   above <see cref="RedBaseMinCoordinate"/>).
/// - MID_LANE: the bottom-left to top-right diagonal between the bases
///   (<c>|y - x| ≤ MidBandHalfWidthUnits</c>). Same corridor as
///   <see cref="Decisions.LaneRegionClassifier"/>'s MID.
/// - TOP_LANE / BOTTOM_LANE: the rest of the map's top-left and bottom-right halves, jungle and
///   river included. These are map sides, not lane corridors.
/// </summary>
public static class RegionClassifier
{
    public const string Base = "BASE";
    public const string MidLane = "MID_LANE";
    public const string TopLane = "TOP_LANE";
    public const string BottomLane = "BOTTOM_LANE";

    public const int MidBandHalfWidthUnits = 1500;
    public const int BlueBaseMaxCoordinate = 3500;
    public const int RedBaseMinCoordinate = 11500;

    public static string Classify(Position position)
    {
        var (x, y) = (position.X, position.Y);
        if ((x < BlueBaseMaxCoordinate && y < BlueBaseMaxCoordinate) || (x > RedBaseMinCoordinate && y > RedBaseMinCoordinate))
        {
            return Base;
        }

        var diff = y - x;
        if (Math.Abs(diff) <= MidBandHalfWidthUnits)
        {
            return MidLane;
        }

        return diff > 0 ? TopLane : BottomLane;
    }
}
