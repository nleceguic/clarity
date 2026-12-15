using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.Tests.Decisions;

internal static class DecisionTestFixtures
{
    public static ParticipantFrame Frame(long timestamp, int? x, int? y, int currentGold = 0, int jungleMinionsKilled = 0, int minionsKilled = 0, int? damageToChampions = null) => new()
    {
        Timestamp = timestamp,
        Position = x is null || y is null ? null : new Position(x.Value, y.Value),
        CurrentGold = currentGold,
        TotalGold = currentGold,
        Level = 1,
        Xp = 0,
        MinionsKilled = minionsKilled,
        JungleMinionsKilled = jungleMinionsKilled,
        TotalDamageDoneToChampions = damageToChampions,
    };

    public static ParticipantFrameSeries Series(int participantId, int teamId, string teamPosition, string championName, params ParticipantFrame[] frames) => new()
    {
        ParticipantId = participantId,
        Puuid = $"puuid-{participantId}",
        ChampionId = participantId,
        ChampionName = championName,
        TeamId = teamId,
        TeamPosition = teamPosition,
        Summoner1Id = 4,
        Summoner2Id = 11,
        Frames = frames,
    };

    public static ReconstructedTimeline Timeline(IReadOnlyList<ParticipantFrameSeries> series, IReadOnlyList<NormalizedGameEvent> events) => new()
    {
        RiotMatchId = "TEST_MATCH",
        GameVersion = "14.23.1",
        QueueId = 420,
        FrameIntervalMs = 60_000,
        ParticipantFrameSeries = series,
        Events = events,
    };

    public static ChampionKillEvent Kill(long timestamp, int killerId, int victimId, params int[] assists) =>
        Kill(timestamp, killerId, victimId, 5000, 5000, assists);

    public static ChampionKillEvent Kill(long timestamp, int killerId, int victimId, int x, int y, params int[] assists) => new()
    {
        Timestamp = timestamp,
        Type = "CHAMPION_KILL",
        KillerId = killerId,
        VictimId = victimId,
        AssistingParticipantIds = assists,
        Position = new Position(x, y),
        Bounty = 300,
        KillStreakLength = 1,
    };

    public static BuildingDestroyedEvent Tower(long timestamp, int ownerTeamId, int killerId, int x, int y, params int[] assists) => new()
    {
        Timestamp = timestamp,
        Type = "BUILDING_KILL",
        TeamId = ownerTeamId,
        BuildingType = "TOWER_BUILDING",
        LaneType = "MID_LANE",
        KillerId = killerId,
        AssistingParticipantIds = assists,
        Position = new Position(x, y),
    };

    public static MonsterKilledEvent Monster(long timestamp, int killerId, int killerTeamId, string monsterType, int x, int y) => new()
    {
        Timestamp = timestamp,
        Type = "ELITE_MONSTER_KILL",
        KillerId = killerId,
        KillerTeamId = killerTeamId,
        MonsterType = monsterType,
        Position = new Position(x, y),
    };

    public static ItemPurchasedEvent Purchase(long timestamp, int participantId, int itemId) => new()
    {
        Timestamp = timestamp,
        Type = "ITEM_PURCHASED",
        ParticipantId = participantId,
        ItemId = itemId,
    };

    public static WardPlacedEvent Ward(long timestamp, int creatorId, string wardType = "YELLOW_TRINKET") => new()
    {
        Timestamp = timestamp,
        Type = "WARD_PLACED",
        WardType = wardType,
        CreatorId = creatorId,
    };
}
