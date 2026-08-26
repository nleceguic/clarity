using Clarity.Domain.Entities;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.RiotApi.Models;
using Clarity.Persistence.Repositories;

namespace Clarity.Ingestion.AccountLinking;

public sealed class AccountLinkingService(IRiotApiClient riotApiClient, IAccountRepository accountRepository)
    : IAccountLinkingService
{
    private const string RankedSoloQueueType = "RANKED_SOLO_5x5";

    /// <summary>
    /// Clarity supports exactly one region at MVP: EUW (platform routing value "euw1"). Region is
    /// validated and normalized here rather than threaded into per-call Riot routing — Phase 4's
    /// IRiotApiClient is wired to a single statically-configured region for the whole deployment
    /// (RiotApiOptions.PlatformRegion="euw1"/ContinentalRegion="europe"), and there is
    /// deliberately no per-request region override. Expanding beyond EUW is a separate, later
    /// decision — not implemented here.
    /// </summary>
    private const string SupportedRegion = "euw1";

    public async Task<Account> LinkAccountAsync(
        Guid playerId, string gameName, string tagLine, string region, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(region, SupportedRegion, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnsupportedRegionException(region);
        }

        var normalizedRegion = SupportedRegion;

        var accountDto = await ResolveAsync(
            riotApiClient.GetAccountByRiotIdAsync(gameName, tagLine, cancellationToken),
            () => new AccountNotFoundException(gameName, tagLine));

        var summonerDto = await ResolveAsync(
            riotApiClient.GetSummonerByPuuidAsync(accountDto.Puuid, cancellationToken),
            () => new AccountNotFoundException(gameName, tagLine));

        var leagueEntries = await ResolveLeagueEntriesAsync(accountDto.Puuid, cancellationToken);
        var soloQueueEntry = leagueEntries.FirstOrDefault(e => e.QueueType == RankedSoloQueueType);

        var existing = await accountRepository.GetByPuuidAsync(accountDto.Puuid, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        if (existing is not null)
        {
            if (existing.PlayerId != playerId)
            {
                throw new AccountAlreadyLinkedException(accountDto.Puuid, existing.PlayerId);
            }

            existing.RiotGameName = accountDto.GameName ?? gameName;
            existing.RiotTagLine = accountDto.TagLine ?? tagLine;
            existing.IsVerified = true;
            existing.SummonerLevel = summonerDto.SummonerLevel;
            existing.CurrentRankTier = soloQueueEntry?.Tier;
            existing.CurrentRankDivision = soloQueueEntry?.Rank;
            existing.CurrentRankLeaguePoints = soloQueueEntry?.LeaguePoints;
            existing.LastSyncedAtUtc = now;

            await accountRepository.UpdateAsync(existing, cancellationToken);
            return existing;
        }

        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = playerId,
            Puuid = accountDto.Puuid,
            RiotGameName = accountDto.GameName ?? gameName,
            RiotTagLine = accountDto.TagLine ?? tagLine,
            Region = normalizedRegion,
            IsVerified = true,
            LinkedAtUtc = now,
            LastSyncedAtUtc = now,
            SummonerLevel = summonerDto.SummonerLevel,
            CurrentRankTier = soloQueueEntry?.Tier,
            CurrentRankDivision = soloQueueEntry?.Rank,
            CurrentRankLeaguePoints = soloQueueEntry?.LeaguePoints,
        };

        await accountRepository.AddAsync(account, cancellationToken);
        return account;
    }

    private static async Task<T> ResolveAsync<T>(
        Task<RiotApiResult<T>> resultTask, Func<AccountLinkingException> notFoundFactory)
    {
        var result = await resultTask;
        return result switch
        {
            RiotApiResult<T>.Success success => success.Value,
            RiotApiResult<T>.NotFound => throw notFoundFactory(),
            RiotApiResult<T>.RateLimited rateLimited => throw new RiotApiRateLimitedException(rateLimited.RetryAfter),
            RiotApiResult<T>.ParseError parseError => throw new RiotApiUnexpectedResponseException(parseError.Message),
            _ => throw new InvalidOperationException($"Unhandled {nameof(RiotApiResult<T>)} case."),
        };
    }

    private async Task<IReadOnlyList<LeagueEntryDto>> ResolveLeagueEntriesAsync(
        string puuid, CancellationToken cancellationToken)
    {
        var result = await riotApiClient.GetLeagueEntriesByPuuidAsync(puuid, cancellationToken);
        return result switch
        {
            RiotApiResult<IReadOnlyList<LeagueEntryDto>>.Success success => success.Value,
            // An unranked player is a valid outcome, not an error — Riot's own by-puuid endpoint
            // returns 200 with an empty array for this case in practice; NotFound is handled the
            // same way defensively so it never blocks a link that otherwise fully succeeded.
            RiotApiResult<IReadOnlyList<LeagueEntryDto>>.NotFound => [],
            RiotApiResult<IReadOnlyList<LeagueEntryDto>>.RateLimited rateLimited =>
                throw new RiotApiRateLimitedException(rateLimited.RetryAfter),
            RiotApiResult<IReadOnlyList<LeagueEntryDto>>.ParseError parseError =>
                throw new RiotApiUnexpectedResponseException(parseError.Message),
            _ => throw new InvalidOperationException($"Unhandled {nameof(RiotApiResult<IReadOnlyList<LeagueEntryDto>>)} case."),
        };
    }
}
