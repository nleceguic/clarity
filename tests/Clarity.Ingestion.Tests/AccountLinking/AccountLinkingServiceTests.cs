using Clarity.Ingestion.AccountLinking;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.RiotApi.Models;
using Clarity.Ingestion.Tests.MatchIngestion;

namespace Clarity.Ingestion.Tests.AccountLinking;

public sealed class AccountLinkingServiceTests
{
    private const string Puuid = "test-puuid-123";

    private static AccountDto SuccessAccountDto() => new() { Puuid = Puuid, GameName = "Faded Sky", TagLine = "EUW" };
    private static SummonerDto SuccessSummonerDto(long level = 250) => new()
    {
        Puuid = Puuid,
        ProfileIconId = 1,
        RevisionDate = 1732300800000,
        SummonerLevel = level,
    };
    private static LeagueEntryDto SoloQueueEntry(string tier = "GOLD", string rank = "II", int lp = 42) => new()
    {
        Puuid = Puuid,
        QueueType = "RANKED_SOLO_5x5",
        Tier = tier,
        Rank = rank,
        LeaguePoints = lp,
        Wins = 50,
        Losses = 45,
        HotStreak = false,
        Veteran = false,
        FreshBlood = false,
        Inactive = false,
    };

    private static FakeRiotApiClient SuccessfulClient() => new()
    {
        AccountResult = new RiotApiResult<AccountDto>.Success(SuccessAccountDto()),
        SummonerResult = new RiotApiResult<SummonerDto>.Success(SuccessSummonerDto()),
        LeagueEntriesResult = new RiotApiResult<IReadOnlyList<LeagueEntryDto>>.Success([SoloQueueEntry()]),
    };

    [Fact]
    public async Task LinkAccountAsync_NewAccount_CreatesExactlyOneRowWithCorrectData()
    {
        var repository = new FakeAccountRepository();
        var service = new AccountLinkingService(SuccessfulClient(), repository, new NoOpTokenBucketLimiter());
        var playerId = Guid.CreateVersion7();

        var account = await service.LinkAccountAsync(playerId, "Faded Sky", "EUW", "euw1");

        Assert.Equal(1, repository.AddCallCount);
        Assert.Equal(0, repository.UpdateCallCount);
        Assert.Equal(playerId, account.PlayerId);
        Assert.Equal(Puuid, account.Puuid);
        Assert.Equal(250, account.SummonerLevel);
        Assert.Equal("GOLD", account.CurrentRankTier);
        Assert.Equal("II", account.CurrentRankDivision);
        Assert.Equal(42, account.CurrentRankLeaguePoints);
        Assert.Equal("euw1", account.Region);
    }

    [Fact]
    public async Task LinkAccountAsync_RegionUppercase_NormalizesToLowercaseEuw1()
    {
        var repository = new FakeAccountRepository();
        var service = new AccountLinkingService(SuccessfulClient(), repository, new NoOpTokenBucketLimiter());

        var account = await service.LinkAccountAsync(Guid.CreateVersion7(), "Faded Sky", "EUW", "EUW1");

        Assert.Equal("euw1", account.Region);
    }

    [Fact]
    public async Task LinkAccountAsync_UnsupportedRegion_ThrowsUnsupportedRegionExceptionWithoutCallingRiot()
    {
        // AccountResult is left at its default (NotFound) deliberately — if region validation
        // did not run first, this test would fail with AccountNotFoundException instead,
        // proving region rejection happens before any Riot API call.
        var client = new FakeRiotApiClient();
        var repository = new FakeAccountRepository();
        var service = new AccountLinkingService(client, repository, new NoOpTokenBucketLimiter());

        var exception = await Assert.ThrowsAsync<UnsupportedRegionException>(
            () => service.LinkAccountAsync(Guid.CreateVersion7(), "Faded Sky", "EUW", "na1"));

        Assert.Equal("na1", exception.Region);
        Assert.Equal(0, repository.AddCallCount);
        Assert.Equal(0, repository.UpdateCallCount);
    }

    [Fact]
    public async Task LinkAccountAsync_AlreadyLinkedToSamePlayer_UpdatesInsteadOfDuplicating()
    {
        var repository = new FakeAccountRepository();
        var playerId = Guid.CreateVersion7();
        repository.Seed(new()
        {
            Id = Guid.CreateVersion7(),
            PlayerId = playerId,
            Puuid = Puuid,
            RiotGameName = "Old Name",
            RiotTagLine = "OLD",
            Region = "euw1",
            LinkedAtUtc = DateTimeOffset.UtcNow.AddDays(-30),
            SummonerLevel = 100,
        });
        var service = new AccountLinkingService(SuccessfulClient(), repository, new NoOpTokenBucketLimiter());

        var account = await service.LinkAccountAsync(playerId, "Faded Sky", "EUW", "euw1");

        Assert.Equal(0, repository.AddCallCount);
        Assert.Equal(1, repository.UpdateCallCount);
        Assert.Equal(250, account.SummonerLevel);
        Assert.Equal("GOLD", account.CurrentRankTier);
    }

    [Fact]
    public async Task LinkAccountAsync_AlreadyLinkedToDifferentPlayer_ThrowsAccountAlreadyLinkedException()
    {
        var repository = new FakeAccountRepository();
        var otherPlayerId = Guid.CreateVersion7();
        repository.Seed(new()
        {
            Id = Guid.CreateVersion7(),
            PlayerId = otherPlayerId,
            Puuid = Puuid,
            RiotGameName = "Faded Sky",
            RiotTagLine = "EUW",
            Region = "euw1",
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 250,
        });
        var service = new AccountLinkingService(SuccessfulClient(), repository, new NoOpTokenBucketLimiter());
        var requestingPlayerId = Guid.CreateVersion7();

        var exception = await Assert.ThrowsAsync<AccountAlreadyLinkedException>(
            () => service.LinkAccountAsync(requestingPlayerId, "Faded Sky", "EUW", "euw1"));

        Assert.Equal(otherPlayerId, exception.LinkedToPlayerId);
        Assert.Equal(0, repository.AddCallCount);
        Assert.Equal(0, repository.UpdateCallCount);
    }

    [Fact]
    public async Task LinkAccountAsync_RiotIdNotFound_ThrowsAccountNotFoundException()
    {
        var client = new FakeRiotApiClient { AccountResult = new RiotApiResult<AccountDto>.NotFound() };
        var service = new AccountLinkingService(client, new FakeAccountRepository(), new NoOpTokenBucketLimiter());

        await Assert.ThrowsAsync<AccountNotFoundException>(
            () => service.LinkAccountAsync(Guid.CreateVersion7(), "Nobody", "0000", "euw1"));
    }

    [Fact]
    public async Task LinkAccountAsync_RiotApiRateLimited_ThrowsRiotApiRateLimitedExceptionWithRetryAfter()
    {
        var client = new FakeRiotApiClient
        {
            AccountResult = new RiotApiResult<AccountDto>.RateLimited(TimeSpan.FromSeconds(5)),
        };
        var service = new AccountLinkingService(client, new FakeAccountRepository(), new NoOpTokenBucketLimiter());

        var exception = await Assert.ThrowsAsync<RiotApiRateLimitedException>(
            () => service.LinkAccountAsync(Guid.CreateVersion7(), "Faded Sky", "EUW", "euw1"));

        Assert.Equal(TimeSpan.FromSeconds(5), exception.RetryAfter);
    }

    [Fact]
    public async Task LinkAccountAsync_WaitsForTheRateLimiterBeforeEachRiotCall()
    {
        var limiter = new NoOpTokenBucketLimiter();
        var service = new AccountLinkingService(SuccessfulClient(), new FakeAccountRepository(), limiter);

        await service.LinkAccountAsync(Guid.CreateVersion7(), "Faded Sky", "EUW", "euw1");

        Assert.Equal(3, limiter.WaitForSlotCallCount);
    }

    [Fact]
    public async Task LinkAccountAsync_RiotApiRateLimited_ReportsItToTheRateLimiter()
    {
        var limiter = new NoOpTokenBucketLimiter();
        var client = new FakeRiotApiClient
        {
            AccountResult = new RiotApiResult<AccountDto>.RateLimited(TimeSpan.FromSeconds(5)),
        };
        var service = new AccountLinkingService(client, new FakeAccountRepository(), limiter);

        await Assert.ThrowsAsync<RiotApiRateLimitedException>(
            () => service.LinkAccountAsync(Guid.CreateVersion7(), "Faded Sky", "EUW", "euw1"));

        Assert.Equal(1, limiter.ReportRateLimitedCallCount);
    }
}
