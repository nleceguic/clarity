namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>One of the 10 per-match participant records nested in <see cref="MatchInfoDto"/>.</summary>
public sealed record ParticipantDto
{
    public required string Puuid { get; init; }

    public required int ParticipantId { get; init; }

    /// <summary>Riot's API reference marks this required (field always present, often as an empty string) — not deprecated at the Match-V5 layer the way Summoner-V4/League-V4's copies are.</summary>
    public required string SummonerId { get; init; }

    /// <summary>Riot's API reference marks this required (field always present, often as an empty string post Riot-ID migration).</summary>
    public required string SummonerName { get; init; }

    /// <summary>Not marked required by Riot's own API reference — kept nullable.</summary>
    public string? RiotIdGameName { get; init; }

    /// <summary>Not marked required by Riot's own API reference — kept nullable.</summary>
    public string? RiotIdTagline { get; init; }

    public required int ChampionId { get; init; }

    public required string ChampionName { get; init; }

    public required int ChampLevel { get; init; }

    public required int TeamId { get; init; }

    public required string TeamPosition { get; init; }

    public required string Lane { get; init; }

    public required string Role { get; init; }

    public required int Kills { get; init; }

    public required int Deaths { get; init; }

    public required int Assists { get; init; }

    public required bool Win { get; init; }

    public required int GoldEarned { get; init; }

    public required int GoldSpent { get; init; }

    public required int TotalMinionsKilled { get; init; }

    public required int NeutralMinionsKilled { get; init; }

    public required int VisionScore { get; init; }

    public required int TotalDamageDealtToChampions { get; init; }

    /// <summary>Not marked required by Riot's own API reference — kept nullable.</summary>
    public int? DamageDealtToBuildings { get; init; }

    public required int DamageDealtToObjectives { get; init; }

    public required int TotalDamageTaken { get; init; }

    public required int Item0 { get; init; }

    public required int Item1 { get; init; }

    public required int Item2 { get; init; }

    public required int Item3 { get; init; }

    public required int Item4 { get; init; }

    public required int Item5 { get; init; }

    public required int Item6 { get; init; }

    public required int Summoner1Id { get; init; }

    public required int Summoner2Id { get; init; }

    public required PerksDto Perks { get; init; }

    /// <summary>Not marked required by Riot's own API reference — absent for some game modes. Kept nullable.</summary>
    public ChallengesDto? Challenges { get; init; }
}
