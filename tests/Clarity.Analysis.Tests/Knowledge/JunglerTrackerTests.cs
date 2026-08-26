using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Analysis.Knowledge;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Tests.Knowledge;

public sealed class JunglerTrackerTests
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

    private static ParticipantFrameSeries Series(int participantId, int teamId, string teamPosition, params ParticipantFrame[] frames) => new()
    {
        ParticipantId = participantId,
        Puuid = $"puuid-{participantId}",
        ChampionId = 1,
        ChampionName = "Test",
        TeamId = teamId,
        TeamPosition = teamPosition,
        Summoner1Id = 4,
        Summoner2Id = 11,
        Frames = frames,
    };

    [Fact]
    public void DeterminePositionAt_SightingAtExactQueryTimestamp_ReturnsObserved()
    {
        var observer = Series(1, 100, "TOP", Frame(600000, 3000, 13000));
        var jungler = Series(6, 200, "JUNGLE", Frame(600000, 3200, 12800));

        var result = JunglerTracker.DeterminePositionAt(observer, jungler, [], queryTimestamp: 600000);

        Assert.Equal(KnowledgeState.Observed, result.State);
        Assert.Equal(0, result.SecondsAgo);
        Assert.Equal("TOP_LANE", result.Region);
    }

    [Fact]
    public void DeterminePositionAt_QueryAfterLastSighting_DecaysToLastKnownWithCorrectSecondsAgo()
    {
        var observer = Series(1, 100, "TOP", Frame(1200000, 3000, 13000));
        var jungler = Series(6, 200, "JUNGLE", Frame(1200000, 3200, 12800));

        var result = JunglerTracker.DeterminePositionAt(observer, jungler, [], queryTimestamp: 1218000);

        Assert.Equal(KnowledgeState.LastKnown, result.State);
        Assert.Equal("TOP_LANE", result.Region);
        Assert.Equal(1200000, result.LastSeenTimestamp);
        Assert.Equal(18, result.SecondsAgo);
    }

    [Fact]
    public void DeterminePositionAt_NoSightingEver_ReturnsUnknown()
    {
        var observer = Series(1, 100, "TOP", Frame(600000, 0, 0));
        var jungler = Series(6, 200, "JUNGLE", Frame(600000, 14000, 14000)); // far away, never sighted

        var result = JunglerTracker.DeterminePositionAt(observer, jungler, [], queryTimestamp: 600000);

        Assert.Equal(KnowledgeState.Unknown, result.State);
        Assert.Null(result.Region);
    }

    [Fact]
    public void DeterminePositionAt_JunglerDiedAfterSighting_ResetsToUnknownRatherThanStaleLastKnown()
    {
        var observer = Series(1, 100, "TOP", Frame(600000, 3000, 13000), Frame(660000, 3000, 13000));
        var jungler = Series(6, 200, "JUNGLE", Frame(600000, 3200, 12800), Frame(660000, 3200, 12800));
        // Jungler dies at 620000, after the 600000 sighting but before the query — that sighting
        // must not be reported as "last known", since it predates a death (respawn resets state).
        NormalizedGameEvent[] events = [new ChampionKillEvent
        {
            Timestamp = 620000, Type = "CHAMPION_KILL", KillerId = 1, VictimId = 6,
            AssistingParticipantIds = [], Position = new Position(3200, 12800), Bounty = 300, KillStreakLength = 1,
        }];

        var result = JunglerTracker.DeterminePositionAt(observer, jungler, events, queryTimestamp: 640000);

        Assert.Equal(KnowledgeState.Unknown, result.State);
    }

    [Fact]
    public void DeterminePositionAt_SightingAfterDeath_IsUsedNormally()
    {
        var observer = Series(1, 100, "TOP", Frame(600000, 3000, 13000), Frame(660000, 3000, 13000));
        var jungler = Series(6, 200, "JUNGLE", Frame(600000, 3200, 12800), Frame(660000, 3200, 12800));
        NormalizedGameEvent[] events = [new ChampionKillEvent
        {
            Timestamp = 610000, Type = "CHAMPION_KILL", KillerId = 1, VictimId = 6,
            AssistingParticipantIds = [], Position = new Position(3200, 12800), Bounty = 300, KillStreakLength = 1,
        }];

        var result = JunglerTracker.DeterminePositionAt(observer, jungler, events, queryTimestamp: 660000);

        Assert.Equal(KnowledgeState.Observed, result.State);
    }
}
