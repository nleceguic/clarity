using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Clarity.Domain.Entities;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.Tests.AccountLinking;
using Clarity.Ingestion.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Clarity.Ingestion.Tests.MatchIngestion;

public sealed class MatchIngestionJobTests
{
    private const string Puuid = "match-ingestion-test-puuid";

    private static string LoadFixture(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private static MatchIngestionJob BuildJob(
        Func<HttpRequestMessage, HttpResponseMessage> responder, FakeMatchRepository matchRepository, Guid accountId)
    {
        var httpClient = new HttpClient(new FixtureHttpMessageHandler(responder));
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(httpClient),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));

        var accountRepository = new FakeAccountRepository();
        accountRepository.Seed(new Account
        {
            Id = accountId,
            PlayerId = Guid.CreateVersion7(),
            Puuid = Puuid,
            RiotGameName = "Faded Sky",
            RiotTagLine = "EUW",
            Region = "euw1",
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        });

        return new MatchIngestionJob(
            riotClient, accountRepository, matchRepository, new FakeParticipantRepository(), new NoOpTokenBucketLimiter(),
            new MatchIngestionOptions(), NullLogger<MatchIngestionJob>.Instance);
    }

    private static Func<HttpRequestMessage, HttpResponseMessage> FixedResponder(IReadOnlyList<string> matchIds) => request =>
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/ids"))
        {
            return JsonResponse(HttpStatusCode.OK, JsonSerializer.Serialize(matchIds));
        }

        if (path.EndsWith("timeline"))
        {
            return JsonResponse(HttpStatusCode.OK, LoadFixture("timeline_full.json"));
        }

        return JsonResponse(HttpStatusCode.OK, LoadFixture("match_full.json"));
    };

    [Fact]
    public async Task IngestRecentMatchesAsync_TwoNewMatches_IngestsBoth()
    {
        var matchIds = new[] { "NA1_1000000001", "NA1_1000000002" };
        var responder = FixedResponder(matchIds);
        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(responder, matchRepository, accountId);

        var result = await job.IngestRecentMatchesAsync(accountId, count: 2);

        Assert.Equal(2, result.NewMatchesIngested);
        Assert.Equal(2, matchRepository.AddedMatches.Count);
        Assert.Contains(matchRepository.AddedMatches, a => a.Match.RiotMatchId == matchIds[0]);
        Assert.Contains(matchRepository.AddedMatches, a => a.Match.RiotMatchId == matchIds[1]);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_AlreadyIngestedMatch_IsSkipped()
    {
        var matchIds = new[] { "NA1_2000000001" };
        var responder = FixedResponder(matchIds);
        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(responder, matchRepository, accountId);

        await job.IngestRecentMatchesAsync(accountId, count: 1);
        var second = await job.IngestRecentMatchesAsync(accountId, count: 1);

        Assert.Equal(0, second.NewMatchesIngested);
        Assert.Equal(1, second.AlreadyIngested);
        Assert.Single(matchRepository.AddedMatches);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_RateLimitedOnSecondMatch_RetriesAndIngestsBoth()
    {
        var matchIds = new[] { "NA1_3000000001", "NA1_3000000002" };
        var attemptedSecondMatch = false;

        HttpResponseMessage Responder(HttpRequestMessage request)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/ids"))
            {
                return JsonResponse(HttpStatusCode.OK, JsonSerializer.Serialize(matchIds));
            }

            if (path.EndsWith(matchIds[1]) && !path.EndsWith("timeline") && !attemptedSecondMatch)
            {
                attemptedSecondMatch = true;
                var response = JsonResponse((HttpStatusCode)429, "{}");
                response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
                return response;
            }

            if (path.EndsWith("timeline"))
            {
                return JsonResponse(HttpStatusCode.OK, LoadFixture("timeline_full.json"));
            }

            return JsonResponse(HttpStatusCode.OK, LoadFixture("match_full.json"));
        }

        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(Responder, matchRepository, accountId);

        var result = await job.IngestRecentMatchesAsync(accountId, count: 2);

        Assert.Equal(2, result.NewMatchesIngested);
        Assert.Contains(matchRepository.AddedMatches, a => a.Match.RiotMatchId == matchIds[1]);
        Assert.True(attemptedSecondMatch);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_MatchNotFound_SkipsAndContinuesBatch()
    {
        var matchIds = new[] { "NA1_4000000001", "NA1_4000000002" };

        HttpResponseMessage Responder(HttpRequestMessage request)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/ids"))
            {
                return JsonResponse(HttpStatusCode.OK, JsonSerializer.Serialize(matchIds));
            }

            if (path.EndsWith(matchIds[0]) && !path.EndsWith("timeline"))
            {
                return JsonResponse(HttpStatusCode.NotFound, "{}"); // remade/cancelled game
            }

            if (path.EndsWith("timeline"))
            {
                return JsonResponse(HttpStatusCode.OK, LoadFixture("timeline_full.json"));
            }

            return JsonResponse(HttpStatusCode.OK, LoadFixture("match_full.json"));
        }

        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(Responder, matchRepository, accountId);

        var result = await job.IngestRecentMatchesAsync(accountId, count: 2);

        Assert.Equal(1, result.NewMatchesIngested);
        Assert.Equal(1, result.SkippedNotFound);
        Assert.Contains(matchRepository.AddedMatches, a => a.Match.RiotMatchId == matchIds[1]);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_20FreshRankedMatches_CostsExactlyOnePlusTwoNRequests()
    {
        // Verifies the acceptance criterion tied to Spec §8.4's ≈42-request estimate (2 + 2N for
        // N=20): 1 match-ID-list request + one match-detail request per candidate + one timeline
        // request per candidate that turns out to be ranked (all 20 are ranked here).
        var matchIds = Enumerable.Range(1, 20).Select(i => $"NA1_9{i:D9}").ToArray();
        var requestCount = 0;

        HttpResponseMessage Responder(HttpRequestMessage request)
        {
            requestCount++;
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/ids"))
            {
                return JsonResponse(HttpStatusCode.OK, JsonSerializer.Serialize(matchIds));
            }

            if (path.EndsWith("timeline"))
            {
                return JsonResponse(HttpStatusCode.OK, LoadFixture("timeline_full.json"));
            }

            return JsonResponse(HttpStatusCode.OK, LoadFixture("match_full.json"));
        }

        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(Responder, matchRepository, accountId);

        var result = await job.IngestRecentMatchesAsync(accountId, count: 20);

        Assert.Equal(20, result.NewMatchesIngested);
        Assert.Equal(1 + (2 * 20), requestCount); // 41 — one fewer than Spec §8.4's "≈42" (2 + 2N) rough estimate
    }
}
