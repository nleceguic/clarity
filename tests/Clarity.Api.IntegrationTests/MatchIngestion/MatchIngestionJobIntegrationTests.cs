using System.Net;
using System.Text.Json;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Domain.Entities;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Clarity.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Clarity.Api.IntegrationTests.MatchIngestion;

[Collection(PostgresCollection.Name)]
public sealed class MatchIngestionJobIntegrationTests(PostgresFixture fixture)
{
    /// <summary>
    /// Generates a fresh 3-id set per test — a shared static array would collide once more than one
    /// test in this class (or file) has run against the shared Postgres container, since
    /// <c>matches.riot_match_id</c> is unique and row-count assertions scope to these exact ids.
    /// </summary>
    private static string[] NewMatchIds() => [$"NA1_{Guid.NewGuid()}", $"NA1_{Guid.NewGuid()}", $"NA1_{Guid.NewGuid()}"];

    private async Task<Guid> SeedAccountAsync()
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Ingestion Test Player", Email = $"ingestion-test-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Puuid = $"integration-ingestion-puuid-{Guid.NewGuid()}",
            RiotGameName = "Faded Sky",
            RiotTagLine = "EUW",
            Region = "euw1",
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        };
        dbContext.Players.Add(player);
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync();
        return account.Id;
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private static string BuildMatchJson(string matchId) => $$"""
        {
          "metadata": { "dataVersion": "2", "matchId": "{{matchId}}", "participants": [] },
          "info": {
            "gameCreation": 1732300800000, "gameDuration": 1800, "gameEndTimestamp": 1732302600000,
            "gameId": 1, "gameMode": "CLASSIC", "gameName": "test", "gameStartTimestamp": 1732300800000,
            "gameType": "MATCHED_GAME", "gameVersion": "14.23.1", "mapId": 11, "platformId": "NA1",
            "queueId": 420, "participants": [], "teams": []
          }
        }
        """;

    private static string BuildTimelineJson() => $$"""
        {
          "metadata": { "dataVersion": "2", "matchId": "unused", "participants": [] },
          "info": { "frameInterval": 60000, "gameId": 1, "participants": [], "frames": [] }
        }
        """;

    private static HttpResponseMessage StandardResponder(
        HttpRequestMessage request, string[] matchIds, Action<string>? onMatchDetailRequested = null)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/ids"))
        {
            return JsonResponse(HttpStatusCode.OK, JsonSerializer.Serialize(matchIds));
        }

        if (path.EndsWith("/timeline"))
        {
            return JsonResponse(HttpStatusCode.OK, BuildTimelineJson());
        }

        var requestedMatchId = matchIds.Single(id => path.EndsWith(id));
        onMatchDetailRequested?.Invoke(requestedMatchId);
        return JsonResponse(HttpStatusCode.OK, BuildMatchJson(requestedMatchId));
    }

    private static MatchIngestionJob BuildJob(
        Func<HttpRequestMessage, HttpResponseMessage> responder, Persistence.ClarityDbContext dbContext)
    {
        var httpClient = new HttpClient(new FixtureHttpMessageHandler(responder));
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(httpClient),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));

        return new MatchIngestionJob(
            riotClient, new AccountRepository(dbContext), new MatchRepository(dbContext), new ParticipantRepository(dbContext),
            new NoOpLimiter(), new MatchIngestionOptions(), NullLogger<MatchIngestionJob>.Instance);
    }

    private sealed class NoOpLimiter : ITokenBucketLimiter
    {
        public Task WaitForSlotAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void ReportRateLimited(TimeSpan? retryAfter)
        {
        }
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_SeededAccount_InsertsExactRowCount_AndIsIdempotentOnRerun()
    {
        var accountId = await SeedAccountAsync();
        var matchIds = NewMatchIds();

        await using (var dbContext = fixture.CreateDbContext())
        {
            var job = BuildJob(request => StandardResponder(request, matchIds), dbContext);
            var result = await job.IngestRecentMatchesAsync(accountId, count: 3);
            Assert.Equal(3, result.NewMatchesIngested);
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            Assert.Equal(3, await dbContext.Matches.CountAsync(m => matchIds.Contains(m.RiotMatchId)));
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            var job = BuildJob(request => StandardResponder(request, matchIds), dbContext);
            var result = await job.IngestRecentMatchesAsync(accountId, count: 3);
            Assert.Equal(0, result.NewMatchesIngested);
            Assert.Equal(3, result.AlreadyIngested);
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            Assert.Equal(3, await dbContext.Matches.CountAsync(m => matchIds.Contains(m.RiotMatchId)));
        }
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_CancelledAfterFirstMatch_LeavesNoPartialRowForTheSecondMatch()
    {
        var accountId = await SeedAccountAsync();
        var matchIds = NewMatchIds();
        using var cts = new CancellationTokenSource();

        HttpResponseMessage Responder(HttpRequestMessage request) => StandardResponder(request, matchIds, onMatchDetailRequested: matchId =>
        {
            if (matchId == matchIds[1])
            {
                cts.Cancel();
            }
        });

        await using var dbContext = fixture.CreateDbContext();
        var job = BuildJob(Responder, dbContext);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => job.IngestRecentMatchesAsync(accountId, count: 3, cts.Token));

        await using var verifyDbContext = fixture.CreateDbContext();
        var matches = await verifyDbContext.Matches.Where(m => matchIds.Contains(m.RiotMatchId)).ToListAsync();

        Assert.Single(matches);
        Assert.Equal(matchIds[0], matches[0].RiotMatchId);
    }
}
