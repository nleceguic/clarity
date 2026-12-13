namespace Clarity.Contracts.Accounts;

/// <summary>One row of GET /api/v1/accounts — one of the caller's own linked Riot accounts.</summary>
public sealed record AccountSummaryResponse(
    Guid AccountId, string RiotGameName, string RiotTagLine, string Region, long SummonerLevel, CurrentRankResponse? CurrentRank);
