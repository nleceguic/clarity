using System.Net;
using Clarity.Api.Controllers;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Contracts.Accounts;
using Clarity.Contracts.Analysis;
using Clarity.Domain.Entities;
using Clarity.Ingestion.AccountLinking;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RiotApi;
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
        Guid callerPlayerId,
        IMatchIngestionJob? matchIngestionJob = null,
        Fakes.StubMatchAnalysisRunner? matchAnalysisRunner = null)
    {
        var httpClient = new HttpClient(new FixtureHttpMessageHandler(riotResponder));
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(httpClient),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));

        var accountRepository = new AccountRepository(dbContext);
        var service = new AccountLinkingService(riotClient, accountRepository);
        var controller = new AccountsController(
            service, accountRepository,
            matchIngestionJob ?? new Fakes.StubMatchIngestionJob(new MatchIngestionResult(0, 0, 0, 0, 0, [], [], [])),
            matchAnalysisRunner ?? new Fakes.StubMatchAnalysisRunner(),
            new Fakes.StubPlayerProfileCalculator(),
            new Fakes.StubPlayerAnalysisRunner(new AnalysisRunResponse(Guid.Empty, "Completed", true, null, 0, 0, 0, DateTimeOffset.UtcNow)),
            new Fakes.StubChampionRecommendationCalculator(),
            NullLogger<AccountsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        TestAuthentication.SetCallerPlayerId(controller.HttpContext, callerPlayerId);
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
        var controller = BuildController(RiotSuccessResponder(puuid), dbContext, playerId);

        var result = await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<LinkAccountResponse>(okResult.Value);
        Assert.Equal(puuid, response.Puuid);
        Assert.Equal(250, response.SummonerLevel);
        Assert.NotNull(response.CurrentRank);
        Assert.Equal("GOLD", response.CurrentRank.Tier);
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
        var httpClient = new HttpClient(new FixtureHttpMessageHandler(RiotSuccessResponder(UniquePuuid())));
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(httpClient),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));
        var accountRepository = new AccountRepository(dbContext);
        var service = new AccountLinkingService(riotClient, accountRepository);
        var controller = new AccountsController(
            service, accountRepository,
            new Fakes.StubMatchIngestionJob(new MatchIngestionResult(0, 0, 0, 0, 0, [], [], [])),
            new Fakes.StubMatchAnalysisRunner(),
            new Fakes.StubPlayerProfileCalculator(),
            new Fakes.StubPlayerAnalysisRunner(new AnalysisRunResponse(Guid.Empty, "Completed", true, null, 0, 0, 0, DateTimeOffset.UtcNow)),
            new Fakes.StubChampionRecommendationCalculator(),
            NullLogger<AccountsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        // Deliberately no TestAuthentication.SetCallerPlayerId call — no caller identity.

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
    public async Task Ingest_OwnAccount_ReturnsOkWithIngestionCounts()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var stubJob = new Fakes.StubMatchIngestionJob(new MatchIngestionResult(10, 3, 7, 2, 1, [], [], []));
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId, stubJob);

        var linkResult = await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);
        var accountId = Assert.IsType<LinkAccountResponse>(Assert.IsType<OkObjectResult>(linkResult).Value).AccountId;

        var result = await controller.Ingest(accountId, count: 15, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<IngestMatchesResponse>(okResult.Value);
        Assert.Equal(3, response.NewMatchesIngested);
        Assert.Equal(15, stubJob.LastCount);
        Assert.Equal(accountId, stubJob.LastAccountId);
    }

    [Fact]
    public async Task Ingest_AnalyzesNewlyIngestedAndNewlyLinkedExistingMatches()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var newMatchId = Guid.CreateVersion7();
        var linkedMatchId = Guid.CreateVersion7();
        var stubJob = new Fakes.StubMatchIngestionJob(new MatchIngestionResult(2, 1, 1, 0, 0, [newMatchId], [linkedMatchId], []));
        var analysisRunner = new Fakes.StubMatchAnalysisRunner();
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, playerId, stubJob, analysisRunner);

        var linkResult = await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);
        var accountId = Assert.IsType<LinkAccountResponse>(Assert.IsType<OkObjectResult>(linkResult).Value).AccountId;

        await controller.Ingest(accountId, count: null, CancellationToken.None);

        Assert.Equal([newMatchId, linkedMatchId], analysisRunner.AnalyzedMatchIds);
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
        var controller = BuildController(RiotSuccessResponder(UniquePuuid()), dbContext, Guid.CreateVersion7());
        TestAuthentication.ClearCallerPlayerId(controller.HttpContext);

        var result = await controller.Ingest(Guid.CreateVersion7(), count: null, CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }
}
