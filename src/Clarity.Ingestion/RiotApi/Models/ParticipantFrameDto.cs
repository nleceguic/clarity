namespace Clarity.Ingestion.RiotApi.Models;

public sealed record ParticipantFrameDto
{
    public required int ParticipantId { get; init; }

    public required PositionDto Position { get; init; }

    public required int CurrentGold { get; init; }

    public required int GoldPerSecond { get; init; }

    public required int TotalGold { get; init; }

    public required int Level { get; init; }

    public required int Xp { get; init; }

    public required int MinionsKilled { get; init; }

    public required int JungleMinionsKilled { get; init; }

    public required int TimeEnemySpentControlled { get; init; }

    public required DamageStatsDto DamageStats { get; init; }

    public required ChampionStatsDto ChampionStats { get; init; }
}

public sealed record PositionDto
{
    public required int X { get; init; }

    public required int Y { get; init; }
}

public sealed record DamageStatsDto
{
    public required int TotalDamageDone { get; init; }

    public required int TotalDamageDoneToChampions { get; init; }

    public required int TotalDamageTaken { get; init; }
}

public sealed record ChampionStatsDto
{
    public required int Health { get; init; }

    public required int HealthMax { get; init; }

    public required int Armor { get; init; }

    public required int MagicResist { get; init; }

    public required int AttackDamage { get; init; }

    public required int AbilityPower { get; init; }

    /// <summary>Riot's JSON key is "movementSpeed", not "moveSpeed" — verified against the live API reference.</summary>
    public required int MovementSpeed { get; init; }
}
