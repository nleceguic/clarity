using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.RiotApi.Models;

namespace Clarity.Ingestion.Tests.AccountLinking;

/// <summary>Hand-written test double — this repo has no mocking framework dependency; Phase 4 established the hand-written-fake convention (see Ingestion.Tests/Fakes).</summary>
internal sealed class FakeRiotApiClient : IRiotApiClient
{
    public RiotApiResult<AccountDto> AccountResult { get; set; } = new RiotApiResult<AccountDto>.NotFound();
    public RiotApiResult<SummonerDto> SummonerResult { get; set; } = new RiotApiResult<SummonerDto>.NotFound();
    public RiotApiResult<IReadOnlyList<LeagueEntryDto>> LeagueEntriesResult { get; set; } =
        new RiotApiResult<IReadOnlyList<LeagueEntryDto>>.Success([]);

    public Task<RiotApiResult<AccountDto>> GetAccountByRiotIdAsync(
        string gameName, string tagLine, CancellationToken cancellationToken = default) =>
        Task.FromResult(AccountResult);

    public Task<RiotApiResult<SummonerDto>> GetSummonerByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default) =>
        Task.FromResult(SummonerResult);

    public Task<RiotApiResult<IReadOnlyList<LeagueEntryDto>>> GetLeagueEntriesByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default) =>
        Task.FromResult(LeagueEntriesResult);

    public Task<RiotApiResult<IReadOnlyList<string>>> GetMatchIdsByPuuidAsync(
        string puuid, int count = 20, int start = 0, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Not used by AccountLinkingService.");

    public Task<RiotApiResult<MatchDto>> GetMatchByIdAsync(
        string matchId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Not used by AccountLinkingService.");

    public Task<RiotApiResult<MatchTimelineDto>> GetMatchTimelineByIdAsync(
        string matchId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Not used by AccountLinkingService.");
}
