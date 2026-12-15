namespace Clarity.Contracts.Accounts;

/// <summary>
/// <see cref="AnalysisRunId"/>: the sync run that linking started (or the account's already active one),
/// pollable at GET /api/v1/analysis/{id}. Null only if the run could not be queued; linking still succeeded
/// and POST /api/v1/accounts/{id}/ingest can start it.
/// </summary>
public sealed record LinkAccountResponse(Guid AccountId, string Puuid, long SummonerLevel, CurrentRankResponse? CurrentRank, Guid? AnalysisRunId);

public sealed record CurrentRankResponse(string Tier, string Division, int LeaguePoints);
