namespace Clarity.Contracts.Accounts;

public sealed record LinkAccountResponse(Guid AccountId, string Puuid, long SummonerLevel, CurrentRankResponse? CurrentRank);

public sealed record CurrentRankResponse(string Tier, string Division, int LeaguePoints);
