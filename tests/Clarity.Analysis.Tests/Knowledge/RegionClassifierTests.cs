using Clarity.Analysis.Decisions;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.Knowledge;

namespace Clarity.Analysis.Tests.Knowledge;

public sealed class RegionClassifierTests
{
    [Theory]
    [InlineData(7400, 7400, "MID_LANE")]    // mid lane center
    [InlineData(4500, 5600, "MID_LANE")]    // mid lane, blue side
    [InlineData(10200, 9300, "MID_LANE")]   // mid lane, red side
    [InlineData(1000, 1000, "BASE")]        // blue fountain
    [InlineData(3000, 1100, "BASE")]        // blue bot inhibitor
    [InlineData(14000, 14000, "BASE")]      // red fountain
    [InlineData(3800, 7900, "TOP_LANE")]    // blue buff: top side of the map
    [InlineData(5007, 10471, "TOP_LANE")]   // baron pit
    [InlineData(1500, 9000, "TOP_LANE")]    // top lane
    [InlineData(7800, 4000, "BOTTOM_LANE")] // blue-side red buff: bottom side of the map
    [InlineData(9866, 4414, "BOTTOM_LANE")] // dragon pit
    [InlineData(13500, 6000, "BOTTOM_LANE")] // bot lane
    public void Classify_KnownMapPositions_ReturnsTheirArea(int x, int y, string expected)
    {
        Assert.Equal(expected, RegionClassifier.Classify(new Position(x, y)));
    }

    [Fact]
    public void Classify_NeverLabelsTheMidDiagonalAsRiver()
    {
        for (var i = 0; i <= 14800; i += 100)
        {
            Assert.NotEqual("RIVER", RegionClassifier.Classify(new Position(i, i)));
        }
    }

    [Fact]
    public void Classify_EveryPositionInTheMidLaneCorridor_IsMidLane()
    {
        for (var x = 0; x <= 14800; x += 100)
        {
            for (var y = 0; y <= 14800; y += 100)
            {
                var position = new Position(x, y);
                if (LaneRegionClassifier.Classify(position) == LaneRegionClassifier.Mid)
                {
                    Assert.Equal(RegionClassifier.MidLane, RegionClassifier.Classify(position));
                }
            }
        }
    }
}
