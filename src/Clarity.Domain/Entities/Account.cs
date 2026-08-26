namespace Clarity.Domain.Entities;

/// <summary>A linked Riot account. 1—N <see cref="Match"/> participation via <see cref="Participant"/>.</summary>
public sealed class Account
{
    public required Guid Id { get; init; }
    public required Guid PlayerId { get; init; }
    public required string Puuid { get; init; }
    public required string RiotGameName { get; set; }
    public required string RiotTagLine { get; set; }
    public required string Region { get; init; }
    public bool IsVerified { get; set; }
    public required DateTimeOffset LinkedAtUtc { get; init; }
    public DateTimeOffset? LastSyncedAtUtc { get; set; }

    /// <summary>Cached from Summoner-V4 at link/re-link time (Spec REQ-DATA-001).</summary>
    public required long SummonerLevel { get; set; }

    /// <summary>Cached ranked-solo (RANKED_SOLO_5x5) tier/division/LP from League-V4 at link/re-link time. All three are null together when the account is unranked in solo queue.</summary>
    public string? CurrentRankTier { get; set; }
    public string? CurrentRankDivision { get; set; }
    public int? CurrentRankLeaguePoints { get; set; }
}
