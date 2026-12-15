using System.Net;
using Clarity.Api.Controllers;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Api.Services;
using Clarity.Contracts.Accounts;
using Clarity.Contracts.Analysis;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Ingestion.AccountLinking;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.Runs;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Clarity.Api.IntegrationTests.Controllers;

[Collection(PostgresCollection.Name)]
public sealed class AccountsControllerTests(PostgresFixture fixture)
{
    private static AccountsController BuildController(
        Func<HttpRequestMessage, HttpResponseMessage> riotResponder,
        Persistence.ClarityDbContext dbContext,
        Guid? callerPlayerId,
        RecordingBackgroundJobClient? jobs = null,
        TimeProvider? timeProvider = null)
    {
        var httpClient = new HttpClient(new FixtureHttpMessageHandler(riotResponder));
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(httpClient),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));

        var accountRepository = new AccountRepository(dbContext);
        var service = new AccountLinkingService(riotClient, accountRepository, new TokenBucketLimiter(RateLimiterOptions.AccountLinkingShare(), new SystemClock()));
        var scheduler = new AnalysisRunScheduler(
            new AnalysisRunRepository(dbContext), jobs ?? new RecordingBackgroundJobClient(), timeProvider ?? TimeProvider.System,
            NullLogger<AnalysisRunScheduler>.Instance);
        var controller = new AccountsController(service, accountRepository, scheduler, NullLogger<AccountsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        if (callerPlayerId is { } id)
        {
            TestAuthentication.SetCallerPlayerId(controller.HttpContext, id);
        }

        return controller;
    }

    private async Task<Guid> CreatePlayerAsync()
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player
        {
            Id = Guid.CreateVersion7(),
            DisplayName = "Integration Test Player",
            Email = $"accounts-test-{Guid.NewGuid()}@test.clarity.dev",
            PasswordHash = "test-hash",
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
        dbContext.Players.Add(player);
        await dbContext.SaveChangesAsync();
        return player.Id;
    }

    private async Task<Guid> CreateAccountAsync(Guid playerId)
    {
        await using var dbContext = fixture.CreateDbContext();
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = playerId,
            Puuid = UniquePuuid(),
            RiotGameName = "Faded Sky",
            RiotTagLine = "EUW",
            Region = "euw1",
            IsVerified = true,
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 250,
        };
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync();
        return account.Id;
    }

    /// <summary>
    /// Each test generates its own <paramref name="puuid"/> (rather than a shared constant) — the
    /// shared Postgres container backing this whole test class persists rows across every test
    /// method in the run, and <c>accounts.puuid</c> has a unique index, so a fixed value here would
    /// make every test after the first one to successfully link an account collide with it.
    /// </summary>
    private static Func<HttpRequestMessage, HttpResponseMessage> RiotSuccessResponder(string puuid) => request =>
    {
        var path = request.RequestUri!.AbsolutePath;
        string json = path switch
        {
            var p when p.Contains("/riot/account/v1/accounts/by-riot-id/") =>
                $$"""{"puuid":"{{puuid}}","gameName":"Faded Sky","tagLine":"EUW"}""",
            var p when p.Contains("/lol/summoner/v4/summoners/by-puuid/") =>
                $$"""{"puuid":"{{puuid}}","profileIconId":1,"revisionDate":1732300800000,"summonerLevel":250}""",
            var p when p.Contains("/lol/league/v4/entries/by-puuid/") =>
                $$"""[{"leagueId":"league-1","puuid":"{{puuid}}","queueType":"RANKED_SOLO_5x5","tier":"GOLD","rank":"II","leaguePoints":42,"wins":50,"losses":45,"hotStreak":false,"veteran":false,"freshBlood":false,"inactive":false}]""",
            _ => throw new InvalidOperationException($"Unexpected Riot API path: {path}"),
        };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };
    };

    private static string UniquePuuid() => $"integration-test-{Guid.NewGuid()}";

    [Fact]
    public async Task GetAccounts_NoLinkedAccounts_ReturnsEmptyList()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId);

        var result = await controller.GetAccounts(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<List<AccountSummaryResponse>>(okResult.Value);
        Assert.Empty(response);
    }

    [Fact]
    public async Task GetAccounts_AfterLinking_ReturnsTheLinkedAccount()
    {
        var playerId = await CreatePlayerAsync();
        var puuid = UniquePuuid();
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(RiotSuccessResponder(puuid), dbContext, playerId);
        await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);

        var result = await controller.GetAccounts(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<List<AccountSummaryResponse>>(okResult.Value);
        var account = Assert.Single(response);
        Assert.Equal("Faded Sky", account.RiotGameName);
        Assert.Equal("EUW", account.RiotTagLine);
        Assert.Equal("euw1", account.Region);
        Assert.NotNull(account.CurrentRank);
        Assert.Equal("GOLD", account.CurrentRank.Tier);
    }

    [Fact]
    public async Task Link_NewAccount_ReturnsOkWithAccountData()
    {
        var playerId = await CreatePlayerAsync();
        var puuid = UniquePuuid();
        await using var dbContext = fixture.CreateDbContext();
        var jobs = new RecordingBackgroundJobClient();
        var controller = BuildController(RiotSuccessResponder(puuid), dbContext, playerId, jobs);

        var result = await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<LinkAccountResponse>(okResult.Value);
        Assert.Equal(puuid, response.Puuid);
        Assert.Equal(250, response.SummonerLevel);
        Assert.NotNull(response.CurrentRank);
        Assert.Equal("GOLD", response.CurrentRank.Tier);

        // Linking starts the same sync as POST /ingest.
        Assert.NotNull(response.AnalysisRunId);
        Assert.Equal([response.AnalysisRunId.Value], jobs.EnqueuedRunIds);
        var run = await new AnalysisRunRepository(dbContext).GetByIdAsync(response.AnalysisRunId.Value);
        Assert.Equal((AnalysisRunKind.Sync, response.AccountId, 20), (run!.Kind, run.AccountId, run.RequestedMatchCount));
    }

    [Fact]
    public async Task Link_SyncCannotBeQueued_StillLinksTheAccount()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId, new RecordingBackgroundJobClient { FailOnCreate = true });

        var result = await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);

        var response = Assert.IsType<LinkAccountResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Null(response.AnalysisRunId);
        Assert.NotNull(await new AccountRepository(dbContext).GetByIdAsync(response.AccountId));
    }

    [Fact]
    public async Task Link_AccountAlreadyLinkedToDifferentPlayer_ReturnsConflict()
    {
        var firstPlayerId = await CreatePlayerAsync();
        var secondPlayerId = await CreatePlayerAsync();
        var puuid = UniquePuuid();

        await using (var firstDbContext = fixture.CreateDbContext())
        {
            var firstController = BuildController(RiotSuccessResponder(puuid), firstDbContext, firstPlayerId);
            var firstResult = await firstController.Link(
                new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);
            Assert.IsType<OkObjectResult>(firstResult);
        }

        await using var secondDbContext = fixture.CreateDbContext();
        var secondController = BuildController(RiotSuccessResponder(puuid), secondDbContext, secondPlayerId);

        var secondResult = await secondController.Link(
            new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);

        var conflictResult = Assert.IsType<ConflictObjectResult>(secondResult);
        Assert.Equal(StatusCodes.Status409Conflict, conflictResult.StatusCode);
    }

    [Fact]
    public async Task Link_MissingPlayerIdHeader_ReturnsUnauthorized()
    {
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, callerPlayerId: null);

        var result = await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task Link_UnsupportedRegion_ReturnsBadRequest()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId);

        var result = await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "na1"), CancellationToken.None);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequestResult.StatusCode);
    }

    [Fact]
    public async Task Ingest_OwnAccount_Returns202WithLocationAndAQueuedRun()
    {
        var playerId = await CreatePlayerAsync();
        var accountId = await CreateAccountAsync(playerId);
        await using var dbContext = fixture.CreateDbContext();
        var jobs = new RecordingBackgroundJobClient();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId, jobs);

        var result = await controller.Ingest(accountId, count: 15, CancellationToken.None);

        var accepted = Assert.IsType<AcceptedResult>(result);
        var response = Assert.IsType<AnalysisRunResponse>(accepted.Value);
        Assert.Equal($"/api/v1/analysis/{response.RunId}", accepted.Location);
        Assert.Equal(("Sync", "Queued", accountId), (response.Kind, response.Status, response.AccountId));
        Assert.Null(response.MatchesTotal);
        Assert.Null(response.CurrentStep);
        Assert.Equal([response.RunId], jobs.EnqueuedRunIds);
        Assert.Equal(nameof(IAnalysisRunJob.ExecuteAsync), jobs.Jobs[0].Method.Name);
        Assert.Equal(typeof(IAnalysisRunJob), jobs.Jobs[0].Type);

        var run = await new AnalysisRunRepository(dbContext).GetByIdAsync(response.RunId);
        Assert.Equal((playerId, 15, AnalysisRunStatus.Queued), (run!.PlayerId, run.RequestedMatchCount, run.Status));
    }

    [Fact]
    public async Task Ingest_SecondRequestWhileARunIsActive_ReturnsTheSameRunAndEnqueuesOnce()
    {
        var playerId = await CreatePlayerAsync();
        var accountId = await CreateAccountAsync(playerId);
        await using var dbContext = fixture.CreateDbContext();
        var jobs = new RecordingBackgroundJobClient();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId, jobs);

        var first = (AnalysisRunResponse)((AcceptedResult)await controller.Ingest(accountId, count: null, CancellationToken.None)).Value!;
        var secondResult = Assert.IsType<AcceptedResult>(await controller.Ingest(accountId, count: null, CancellationToken.None));

        var second = Assert.IsType<AnalysisRunResponse>(secondResult.Value);
        Assert.Equal(first.RunId, second.RunId);
        Assert.Equal($"/api/v1/analysis/{first.RunId}", secondResult.Location);
        Assert.Single(jobs.Jobs);
    }

    [Fact]
    public async Task Ingest_AfterLinking_ReturnsTheRunTheLinkStarted()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var jobs = new RecordingBackgroundJobClient();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId, jobs);

        var link = (LinkAccountResponse)((OkObjectResult)await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None)).Value!;
        var ingest = (AnalysisRunResponse)((AcceptedResult)await controller.Ingest(link.AccountId, count: null, CancellationToken.None)).Value!;

        Assert.Equal(link.AnalysisRunId, ingest.RunId);
        Assert.Single(jobs.Jobs);
    }

    [Fact]
    public async Task Ingest_PreviousRunEnded_StartsANewRun()
    {
        var playerId = await CreatePlayerAsync();
        var accountId = await CreateAccountAsync(playerId);
        await using var dbContext = fixture.CreateDbContext();
        var jobs = new RecordingBackgroundJobClient();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId, jobs);

        var first = (AnalysisRunResponse)((AcceptedResult)await controller.Ingest(accountId, count: null, CancellationToken.None)).Value!;
        var run = (await new AnalysisRunRepository(dbContext).GetByIdAsync(first.RunId))!;
        run.Status = AnalysisRunStatus.Completed;
        await new AnalysisRunRepository(dbContext).SaveProgressAsync(run);

        var second = (AnalysisRunResponse)((AcceptedResult)await controller.Ingest(accountId, count: null, CancellationToken.None)).Value!;

        Assert.NotEqual(first.RunId, second.RunId);
        Assert.Equal(2, jobs.Jobs.Count);
    }

    [Fact]
    public async Task Ingest_ActiveRunWithoutProgressFor30Minutes_IsMarkedInterruptedAndReplaced()
    {
        var playerId = await CreatePlayerAsync();
        var accountId = await CreateAccountAsync(playerId);
        await using var dbContext = fixture.CreateDbContext();
        var clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId, timeProvider: clock);

        var lost = (AnalysisRunResponse)((AcceptedResult)await controller.Ingest(accountId, count: null, CancellationToken.None)).Value!;
        clock.Now += AnalysisRunScheduler.StaleAfter - TimeSpan.FromSeconds(1);
        var stillActive = (AnalysisRunResponse)((AcceptedResult)await controller.Ingest(accountId, count: null, CancellationToken.None)).Value!;
        clock.Now += TimeSpan.FromSeconds(2);
        var replacement = (AnalysisRunResponse)((AcceptedResult)await controller.Ingest(accountId, count: null, CancellationToken.None)).Value!;

        Assert.Equal(lost.RunId, stillActive.RunId);
        Assert.NotEqual(lost.RunId, replacement.RunId);
        var lostRun = await new AnalysisRunRepository(dbContext).GetByIdAsync(lost.RunId);
        Assert.Equal((AnalysisRunStatus.Failed, AnalysisRunErrorCode.Interrupted), (lostRun!.Status, lostRun.ErrorCode));
    }

    [Fact]
    public async Task Ingest_EnqueueFails_LeavesNoActiveRunBehind()
    {
        var playerId = await CreatePlayerAsync();
        var accountId = await CreateAccountAsync(playerId);
        await using var dbContext = fixture.CreateDbContext();
        var jobs = new RecordingBackgroundJobClient { FailOnCreate = true };
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId, jobs);

        await Assert.ThrowsAsync<InvalidOperationException>(() => controller.Ingest(accountId, count: null, CancellationToken.None));

        Assert.Null(await new AnalysisRunRepository(dbContext).GetActiveForAccountAsync(accountId));
        jobs.FailOnCreate = false;
        Assert.IsType<AcceptedResult>(await controller.Ingest(accountId, count: null, CancellationToken.None));
    }

    [Fact]
    public async Task Ingest_AccountDoesNotExist_ReturnsNotFound()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId);

        var result = await controller.Ingest(Guid.CreateVersion7(), count: null, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
    }

    [Fact]
    public async Task Ingest_AccountBelongsToDifferentPlayer_ReturnsForbidden()
    {
        var ownerPlayerId = await CreatePlayerAsync();
        var otherPlayerId = await CreatePlayerAsync();

        await using var linkDbContext = fixture.CreateDbContext();
        var linkController = BuildController(RiotSuccessResponder(UniquePuuid()), linkDbContext, ownerPlayerId);
        var linkResult = await linkController.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);
        var accountId = Assert.IsType<LinkAccountResponse>(Assert.IsType<OkObjectResult>(linkResult).Value).AccountId;

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, otherPlayerId);

        var result = await controller.Ingest(accountId, count: null, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public async Task Ingest_MissingPlayerIdHeader_ReturnsUnauthorized()
    {
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, callerPlayerId: null);

        var result = await controller.Ingest(Guid.CreateVersion7(), count: null, CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }
}
