using Clarity.Analysis.GameState.Models;

namespace Clarity.Analysis.Decisions;

internal static class Geometry
{
    public static int Distance(Position a, Position b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return (int)Math.Sqrt(((double)dx * dx) + ((double)dy * dy));
    }
}
