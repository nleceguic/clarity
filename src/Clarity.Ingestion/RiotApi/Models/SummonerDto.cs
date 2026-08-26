namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>
/// Summoner-V4 by-puuid response (Spec §8.1). Verified against Riot's live API reference
/// (2026-08): `accountId` no longer exists on this DTO at all — removed, not just deprecated.
/// `id` (encrypted summoner ID) is still present but explicitly documented as deprecated in
/// favor of <see cref="Puuid"/>, so it stays nullable/optional here.
/// </summary>
public sealed record SummonerDto
{
    public string? Id { get; init; }

    public required string Puuid { get; init; }

    public required int ProfileIconId { get; init; }

    public required long RevisionDate { get; init; }

    public required long SummonerLevel { get; init; }
}
