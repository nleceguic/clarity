using Clarity.Ingestion.RiotApi.Models;

namespace Clarity.Ingestion.RiotApi;

/// <summary>
/// Typed client for the five Riot endpoints marked FEASIBLE in Project Spec §8.1. No rate
/// limiting, retry, or persistence here — that's Phase 6. Every method reports success/429/404/
/// parse-error via <see cref="RiotApiResult{T}"/> instead of throwing for those expected outcomes.
/// </summary>
public interface IRiotApiClient
{
    Task<RiotApiResult<AccountDto>> GetAccountByRiotIdAsync(
        string gameName, string tagLine, CancellationToken cancellationToken = default);

    Task<RiotApiResult<SummonerDto>> GetSummonerByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default);

    Task<RiotApiResult<IReadOnlyList<LeagueEntryDto>>> GetLeagueEntriesByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default);

    Task<RiotApiResult<IReadOnlyList<string>>> GetMatchIdsByPuuidAsync(
        string puuid, int count = 20, int start = 0, CancellationToken cancellationToken = default);

    Task<RiotApiResult<MatchDto>> GetMatchByIdAsync(
        string matchId, CancellationToken cancellationToken = default);

    Task<RiotApiResult<MatchTimelineDto>> GetMatchTimelineByIdAsync(
        string matchId, CancellationToken cancellationToken = default);
}
