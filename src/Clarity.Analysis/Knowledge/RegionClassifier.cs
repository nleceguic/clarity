using Clarity.Analysis.GameState.Models;

namespace Clarity.Analysis.Knowledge;

/// <summary>
/// Approximate Summoner's Rift zone classifier. Riot's API exposes no named-zone data — this is a
/// documented simplification (a diagonal-band heuristic across the map's bottom-left-to-top-right
/// river line), tunable like <see cref="VisionModel.WardRadiusUnits"/>. Sufficient for MVP's
/// "which general area" framing (e.g. Spec §13.3's worked example: "last seen top lane").
/// </summary>
public static class RegionClassifier
{
    public const int DiagonalBandHalfWidth = 2500;

    public static string Classify(Position position)
    {
        var diff = position.Y - position.X;
        if (Math.Abs(diff) <= DiagonalBandHalfWidth)
        {
            return "RIVER";
        }

        return diff > DiagonalBandHalfWidth ? "TOP_LANE" : "BOTTOM_LANE";
    }
}
