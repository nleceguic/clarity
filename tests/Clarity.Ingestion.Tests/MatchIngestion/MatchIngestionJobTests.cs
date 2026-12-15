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

    private static Account FixtureAccount(string puuid) => new()
    {
        Id = Guid.CreateVersion7(),
        PlayerId = Guid.CreateVersion7(),
        Puuid = puuid,
        RiotGameName = puuid,
        RiotTagLine = "EUW",
        Region = "euw1",
        LinkedAtUtc = DateTimeOffset.UtcNow,
        SummonerLevel = 100,
    };

    private static MatchIngestionJob BuildJob(
        Func<HttpRequestMessage, HttpResponseMessage> responder, FakeAccountRepository accountRepository,
        FakeMatchRepository matchRepository, FakeParticipantRepository participantRepository)
    {
        var httpClient = new HttpClient(new FixtureHttpMessageHandler(responder));
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(httpClient),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));

        return new MatchIngestionJob(
            riotClient, accountRepository, matchRepository, participantRepository, new NoOpTokenBucketLimiter(),
            new MatchIngestionOptions(), NullLogger<MatchIngestionJob>.Instance);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_MatchStoredByAnotherLinkedAccount_LinksThisAccountFromStoredJson()
    {
        // puuid-p1 and puuid-p2 both played in match_full.json.
        var matchIds = new[] { "NA1_3000000001" };
        var firstAccount = FixtureAccount("puuid-p1");
        var secondAccount = FixtureAccount("puuid-p2");
        var accountRepository = new FakeAccountRepository();
        accountRepository.Seed(firstAccount);
        accountRepository.Seed(secondAccount);
        var matchRepository = new FakeMatchRepository();
        var participantRepository = new FakeParticipantRepository();
        var requestedPaths = new List<string>();
        var responder = FixedResponder(matchIds);
        var job = BuildJob(
            request =>
            {
                requestedPaths.Add(request.RequestUri!.AbsolutePath);
                return responder(request);
            },
            accountRepository, matchRepository, participantRepository);

        await job.IngestRecentMatchesAsync(firstAccount.Id, count: 1);
        requestedPaths.Clear();
        var second = await job.IngestRecentMatchesAsync(secondAccount.Id, count: 1);

        var matchId = Assert.Single(matchRepository.AddedMatches).Match.Id;
        Assert.Equal(0, second.NewMatchesIngested);
        Assert.Equal(1, second.AlreadyIngested);
        Assert.Empty(second.NewlyIngestedMatchIds);
        Assert.Equal([matchId], second.LinkedExistingMatchIds);
        Assert.Equal(["puuid-p1", "puuid-p2"], participantRepository.AddedParticipants.Select(p => p.Puuid));
        var linked = participantRepository.AddedParticipants[1];
        Assert.Equal(secondAccount.Id, linked.AccountId);
        Assert.Equal(matchId, linked.MatchId);
        Assert.All(requestedPaths, path => Assert.EndsWith("/ids", path));
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_AccountAlreadyLinkedToStoredMatch_LinksNothing()
    {
        var matchIds = new[] { "NA1_3000000002" };
        var account = FixtureAccount("puuid-p1");
        var accountRepository = new FakeAccountRepository();
        accountRepository.Seed(account);
        var participantRepository = new FakeParticipantRepository();
        var job = BuildJob(FixedResponder(matchIds), accountRepository, new FakeMatchRepository(), participantRepository);

        await job.IngestRecentMatchesAsync(account.Id, count: 1);
        var second = await job.IngestRecentMatchesAsync(account.Id, count: 1);

        Assert.Empty(second.LinkedExistingMatchIds);
        Assert.Single(participantRepository.AddedParticipants);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_StoredMatchWithoutThisAccount_LinksNothing()
    {
        var matchIds = new[] { "NA1_3000000003" };
        var player = FixtureAccount("puuid-p1");
        var stranger = FixtureAccount("puuid-not-in-match");
        var accountRepository = new FakeAccountRepository();
        accountRepository.Seed(player);
        accountRepository.Seed(stranger);
        var participantRepository = new FakeParticipantRepository();
        var job = BuildJob(FixedResponder(matchIds), accountRepository, new FakeMatchRepository(), participantRepository);

        await job.IngestRecentMatchesAsync(player.Id, count: 1);
        var second = await job.IngestRecentMatchesAsync(stranger.Id, count: 1);

        Assert.Empty(second.LinkedExistingMatchIds);
        Assert.Single(participantRepository.AddedParticipants);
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

    private sealed class RecordingProgress : IMatchIngestionProgress
    {
        public List<string> Events { get; } = [];

        public Task MatchListFetchedAsync(int candidateCount, int alreadyStoredCount, CancellationToken cancellationToken)
        {
            Events.Add($"list:{candidateCount}:{alreadyStoredCount}");
            return Task.CompletedTask;
        }

        public Task MatchProcessedAsync(string riotMatchId, MatchFetchOutcome outcome, CancellationToken cancellationToken)
        {
            Events.Add($"{riotMatchId}:{outcome}");
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_OneMatchFailsAtRiot_MarksItFailedAndIngestsTheRest()
    {
        var matchIds = new[] { "NA1_5000000001", "NA1_5000000002", "NA1_5000000003" };

        HttpResponseMessage Responder(HttpRequestMessage request)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/ids"))
            {
                return JsonResponse(HttpStatusCode.OK, JsonSerializer.Serialize(matchIds));
            }

            if (path.EndsWith(matchIds[1] + "/timeline"))
            {
                return JsonResponse(HttpStatusCode.InternalServerError, "{}");
            }

            return path.EndsWith("timeline")
                ? JsonResponse(HttpStatusCode.OK, LoadFixture("timeline_full.json"))
                : JsonResponse(HttpStatusCode.OK, LoadFixture("match_full.json"));
        }

        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(Responder, matchRepository, accountId);
        var progress = new RecordingProgress();

        var result = await job.IngestRecentMatchesAsync(accountId, count: 3, progress: progress);

        Assert.Equal(2, result.NewMatchesIngested);
        Assert.Equal([matchIds[1]], result.FailedRiotMatchIds);
        Assert.DoesNotContain(matchRepository.AddedMatches, a => a.Match.RiotMatchId == matchIds[1]);
        Assert.Equal(
            ["list:3:0", $"{matchIds[0]}:Stored", $"{matchIds[1]}:Failed", $"{matchIds[2]}:Stored"],
            progress.Events);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_RiotRejectsTheApiKeyMidBatch_StopsTheBatchInsteadOfFailingEveryMatch()
    {
        var matchIds = new[] { "NA1_5100000001", "NA1_5100000002" };

        HttpResponseMessage Responder(HttpRequestMessage request) =>
            request.RequestUri!.AbsolutePath.EndsWith("/ids")
                ? JsonResponse(HttpStatusCode.OK, JsonSerializer.Serialize(matchIds))
                : JsonResponse(HttpStatusCode.Forbidden, "{}");

        var accountId = Guid.CreateVersion7();
        var job = BuildJob(Responder, new FakeMatchRepository(), accountId);

        var ex = await Assert.ThrowsAsync<RiotApiUnexpectedStatusException>(
            () => job.IngestRecentMatchesAsync(accountId, count: 2, progress: new RecordingProgress()));
        Assert.True(ex.IsApiKeyRejected);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_UnparseableMatch_IsReportedAsFailedNotSkipped()
    {
        var matchIds = new[] { "NA1_6000000001" };

        HttpResponseMessage Responder(HttpRequestMessage request) =>
            request.RequestUri!.AbsolutePath.EndsWith("/ids")
                ? JsonResponse(HttpStatusCode.OK, JsonSerializer.Serialize(matchIds))
                : JsonResponse(HttpStatusCode.OK, LoadFixture("match_malformed.json"));

        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(Responder, matchRepository, accountId);
        var progress = new RecordingProgress();

        var result = await job.IngestRecentMatchesAsync(accountId, count: 1, progress: progress);

        Assert.Equal(0, result.NewMatchesIngested);
        Assert.Equal(matchIds, result.FailedRiotMatchIds);
        Assert.Equal(["list:1:0", $"{matchIds[0]}:Failed"], progress.Events);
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
