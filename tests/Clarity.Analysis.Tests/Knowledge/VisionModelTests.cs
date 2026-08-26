using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.Knowledge;

namespace Clarity.Analysis.Tests.Knowledge;

public sealed class VisionModelTests
{
    private static ParticipantFrame Frame(long timestamp, int x, int y) => new()
    {
        Timestamp = timestamp,
        Position = new Position(x, y),
        CurrentGold = 0,
        TotalGold = 0,
        Level = 1,
        Xp = 0,
        MinionsKilled = 0,
        JungleMinionsKilled = 0,
    };

    private static ParticipantFrameSeries Series(int participantId, params ParticipantFrame[] frames) => new()
    {
        ParticipantId = participantId,
        Puuid = $"puuid-{participantId}",
        ChampionId = 1,
        ChampionName = "Test",
        TeamId = 100,
        TeamPosition = "TOP",
        Summoner1Id = 4,
        Summoner2Id = 14,
        Frames = frames,
    };

    [Fact]
    public void FrameProximitySightings_SameTimestampWithinRadius_ProducesSighting()
    {
        var observer = Series(1, Frame(600000, 5000, 5000));
        var target = Series(2, Frame(600000, 5500, 5500)); // distance ≈ 707, within default 2000 radius

        var sightings = VisionModel.FrameProximitySightings(observer, target);

        var sighting = Assert.Single(sightings);
        Assert.Equal(600000, sighting.Timestamp);
        Assert.Equal(5500, sighting.Position.X);
    }

    [Fact]
    public void FrameProximitySightings_SameTimestampBeyondRadius_ProducesNoSighting()
    {
        var observer = Series(1, Frame(600000, 0, 0));
        var target = Series(2, Frame(600000, 10000, 10000)); // distance ≈ 14142, beyond radius

        var sightings = VisionModel.FrameProximitySightings(observer, target);

        Assert.Empty(sightings);
    }

    [Fact]
    public void FrameProximitySightings_MismatchedTimestamps_ProducesNoSighting()
    {
        var observer = Series(1, Frame(600000, 5000, 5000));
        var target = Series(2, Frame(660000, 5000, 5000)); // close position, but no shared frame timestamp

        var sightings = VisionModel.FrameProximitySightings(observer, target);

        Assert.Empty(sightings);
    }

    [Fact]
    public void EstimateWardPosition_UsesMostRecentFrameAtOrBeforePlacementTimestamp()
    {
        var creator = Series(2, Frame(0, 1000, 1000), Frame(60000, 9000, 9000));

        var positionEarly = VisionModel.EstimateWardPosition(creator, wardTimestamp: 30000);
        var positionLate = VisionModel.EstimateWardPosition(creator, wardTimestamp: 70000);

        Assert.Equal(new Position(1000, 1000), positionEarly);
        Assert.Equal(new Position(9000, 9000), positionLate);
    }

    [Fact]
    public void EstimateWardPosition_NoFrameBeforeTimestamp_ReturnsNull()
    {
        var creator = Series(2, Frame(60000, 9000, 9000));

        var position = VisionModel.EstimateWardPosition(creator, wardTimestamp: 100);

        Assert.Null(position);
    }
}
