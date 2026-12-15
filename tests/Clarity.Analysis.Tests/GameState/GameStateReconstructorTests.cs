using Clarity.Analysis.GameState;
using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.Tests.GameState;

public sealed class GameStateReconstructorTests
{
    private static string LoadFixture(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GameState", "Fixtures", fileName));

    private static readonly GameStateReconstructor Reconstructor = new();

    [Fact]
    public void Reconstruct_FullFixture_ProducesTwoSortedParticipantFrameSeries()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("timeline.json"), LoadFixture("match.json"));

        Assert.Equal(2, result.ParticipantFrameSeries.Count);
        Assert.Equal(1, result.ParticipantFrameSeries[0].ParticipantId);
        Assert.Equal(2, result.ParticipantFrameSeries[1].ParticipantId);
        Assert.Equal("Zed", result.ParticipantFrameSeries[0].ChampionName);
        Assert.Equal("puuid-p1", result.ParticipantFrameSeries[0].Puuid);
        Assert.Equal(100, result.ParticipantFrameSeries[0].TeamId);
    }

    [Fact]
    public void Reconstruct_FullFixture_FramesWithinASeriesAreChronologicallySortedWithRealPositions()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("timeline.json"), LoadFixture("match.json"));

        var participant1Frames = result.ParticipantFrameSeries.Single(s => s.ParticipantId == 1).Frames;
        Assert.Equal(2, participant1Frames.Count);
        Assert.Equal(600000, participant1Frames[0].Timestamp);
        Assert.Equal(660000, participant1Frames[1].Timestamp);
        Assert.Equal(5230, participant1Frames[0].Position!.X);
        Assert.Equal(8760, participant1Frames[0].Position!.Y);
        Assert.Equal(6, participant1Frames[0].Level);
    }

    [Fact]
    public void Reconstruct_FullFixture_CarriesCumulativeDamageToChampionsPerFrame()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("timeline.json"), LoadFixture("match.json"));

        var participant1Frames = result.ParticipantFrameSeries.Single(s => s.ParticipantId == 1).Frames;
        Assert.Equal(1100, participant1Frames[0].TotalDamageDoneToChampions);
        Assert.Equal(1600, participant1Frames[1].TotalDamageDoneToChampions);
    }

    [Fact]
    public void Reconstruct_FrameWithoutDamageStats_LeavesDamageUnknown()
    {
        const string timeline = """
            {
              "metadata": { "matchId": "EUW1_1" },
              "info": {
                "frameInterval": 60000,
                "frames": [
                  {
                    "timestamp": 60000,
                    "participantFrames": {
                      "1": { "participantId": 1, "position": { "x": 1, "y": 1 }, "currentGold": 0, "totalGold": 0, "level": 1, "xp": 0, "minionsKilled": 0, "jungleMinionsKilled": 0 }
                    },
                    "events": []
                  }
                ]
              }
            }
            """;

        var result = Reconstructor.Reconstruct(timeline, LoadFixture("match.json"));

        Assert.Null(result.ParticipantFrameSeries.Single().Frames.Single().TotalDamageDoneToChampions);
    }

    [Fact]
    public void Reconstruct_FullFixture_EventsAreChronologicallySortedAcrossFrames()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("timeline.json"), LoadFixture("match.json"));

        Assert.Equal(9, result.Events.Count); // 8 known-type events in frame 1 + 1 unknown in frame 2
        Assert.True(result.Events.Zip(result.Events.Skip(1), (a, b) => a.Timestamp <= b.Timestamp).All(x => x));
    }

    [Fact]
    public void Reconstruct_FullFixture_ClassifiesEachKnownEventTypeCorrectly()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("timeline.json"), LoadFixture("match.json"));

        var kill = Assert.Single(result.Events.OfType<ChampionKillEvent>());
        Assert.Equal(1, kill.KillerId);
        Assert.Equal(2, kill.VictimId);
        Assert.Equal([3], kill.AssistingParticipantIds);

        var wardPlaced = Assert.Single(result.Events.OfType<WardPlacedEvent>());
        Assert.Equal("YELLOW_TRINKET", wardPlaced.WardType);

        var wardKilled = Assert.Single(result.Events.OfType<WardKilledEvent>());
        Assert.Equal("CONTROL_WARD", wardKilled.WardType);

        var monsterKilled = Assert.Single(result.Events.OfType<MonsterKilledEvent>());
        Assert.Equal("DRAGON", monsterKilled.MonsterType);
        Assert.Equal("FIRE_DRAGON", monsterKilled.MonsterSubType);

        var buildingDestroyed = Assert.Single(result.Events.OfType<BuildingDestroyedEvent>());
        Assert.Equal("OUTER_TURRET", buildingDestroyed.TowerType);

        var itemPurchased = Assert.Single(result.Events.OfType<ItemPurchasedEvent>());
        Assert.Equal(3142, itemPurchased.ItemId);

        var skillLevelUp = Assert.Single(result.Events.OfType<SkillLevelUpEvent>());
        Assert.Equal(2, skillLevelUp.SkillSlot);

        var levelUp = Assert.Single(result.Events.OfType<LevelUpEvent>());
        Assert.Equal(6, levelUp.Level);

        var unknown = Assert.Single(result.Events.OfType<UnknownGameEvent>());
        Assert.Equal("OBJECTIVE_BOUNTY_PRESTART", unknown.Type);
    }

    [Fact]
    public void Reconstruct_RemadeGameFixture_DoesNotThrowAndProducesMinimalOutput()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("remade_timeline.json"), LoadFixture("remade_match.json"));

        Assert.Equal(2, result.ParticipantFrameSeries.Count);
        Assert.All(result.ParticipantFrameSeries, s => Assert.Single(s.Frames));
        Assert.Empty(result.Events);
    }

    [Fact]
    public void Reconstruct_IsPure_SameInputProducesEquivalentOutput()
    {
        var timelineJson = LoadFixture("timeline.json");
        var matchJson = LoadFixture("match.json");

        var first = Reconstructor.Reconstruct(timelineJson, matchJson);
        var second = Reconstructor.Reconstruct(timelineJson, matchJson);

        Assert.Equal(first.Events.Count, second.Events.Count);
        Assert.Equal(first.ParticipantFrameSeries.Count, second.ParticipantFrameSeries.Count);
    }
}
