using Clarity.Analysis.Decisions;
using Clarity.Analysis.GameState.Models;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class LaneRegionClassifierTests
{
    [Theory]
    [InlineData(1500, 9000, "TOP")]   // top lane, left edge
    [InlineData(2000, 12800, "TOP")]  // top lane corner
    [InlineData(6000, 13500, "TOP")]  // top lane, top edge
    [InlineData(7400, 7400, "MID")]   // mid lane center
    [InlineData(4500, 5600, "MID")]   // mid lane, blue side
    [InlineData(9000, 1200, "BOT")]   // bot lane, bottom edge
    [InlineData(12800, 2000, "BOT")]  // bot lane corner
    [InlineData(13500, 6000, "BOT")]  // bot lane, right edge
    public void Classify_LanePositions_ReturnsLane(int x, int y, string expected)
    {
        Assert.Equal(expected, LaneRegionClassifier.Classify(new Position(x, y)));
    }

    [Theory]
    [InlineData(1000, 1000)]   // blue base
    [InlineData(14000, 14000)] // red base
    [InlineData(3800, 7900)]   // blue-side jungle (blue buff)
    [InlineData(7800, 4000)]   // blue-side jungle (red buff)
    [InlineData(9866, 4414)]   // dragon pit
    [InlineData(5007, 10471)]  // baron pit
    public void Classify_NonLanePositions_ReturnsNull(int x, int y)
    {
        Assert.Null(LaneRegionClassifier.Classify(new Position(x, y)));
    }
}
