using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Clarity.Api.IntegrationTests;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Clarity.Persistence;
using Clarity.Persistence.Locking;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace Clarity.Worker.IntegrationTests.Jobs;

/// <summary>
/// The real job against Postgres: real MatchIngestionJob and RiotApiClient over a fake HTTP handler that
/// serves the Phase 9a decision fixture for every match id, the real TokenBucketLimiter with its
/// development-key defaults (20/1s, 100/120s), and the real analysis pipeline and calculators.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class AnalysisRunJobIntegrationTests(PostgresFixture fixture, ITestOutputHelper output)
{
    private const string FixturePuuid = "puuid-d1";

    private static string LoadFixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Decisions", name));

    /// <summary>Records each persisted (status, step) so the test can assert the transitions as stored.</summary>
    private sealed class RecordingRunRepository(IAnalysisRunRepository inner) : IAnalysisRunRepository
    {
        public List<(AnalysisRunStatus Status, AnalysisRunStep? Step)> Transitions { get; } = [];

        public Task<AnalysisRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => inner.GetByIdAsync(id, cancellationToken);
        public Task<AnalysisRun?> GetActiveForAccountAsync(Guid accountId, CancellationToken cancellationToken = default) => inner.GetActiveForAccountAsync(accountId, cancellationToken);
        public Task<AnalysisRun?> GetActiveRecomputeForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default) => inner.GetActiveRecomputeForPlayerAsync(playerId, cancellationToken);
        public Task<bool> TryAddAsync(AnalysisRun run, CancellationToken cancellationToken = default) => inner.TryAddAsync(run, cancellationToken);
        public Task<bool> MarkFailedAsync(Guid id, AnalysisRunErrorCode errorCode, DateTimeOffset nowUtc, CancellationToken cancellationToken = default) => inner.MarkFailedAsync(id, errorCode, nowUtc, cancellationToken);

        public async Task<bool> SaveProgressAsync(AnalysisRun run, CancellationToken cancellationToken = default)
        {
            var saved = await inner.SaveProgressAsync(run, cancellationToken);
            if (saved && (Transitions.Count == 0 || Transitions[^1] != (run.Status, run.CurrentStep)))
            {
                Transitions.Add((run.Status, run.CurrentStep));
            }

            return saved;
        }
    }

    private async Task<(Guid PlayerId, Account Account)> SeedAccountAsync()
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Run Job Test", Email = $"run-job-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Puuid = $"run-job-{Guid.CreateVersion7()}",
            RiotGameName = "Run Job Test",
            RiotTagLine = "NA1",
            Region = "na1",
            IsVerified = true,
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        };
        dbContext.Players.Add(player);
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync();
        return (player.Id, account);
    }

    private async Task<AnalysisRun> SeedRunAsync(Guid playerId, Guid accountId, int matchCount)
    {
        var run = new AnalysisRun
        {
            Id = Guid.CreateVersion7(),
            PlayerId = playerId,
            AccountId = accountId,
            Kind = AnalysisRunKind.Sync,
            RequestedMatchCount = matchCount,
            Status = AnalysisRunStatus.Queued,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow,
        };
        await using var dbContext = fixture.CreateDbContext();
        Assert.True(await new AnalysisRunRepository(dbContext).TryAddAsync(run));
        return run;
    }

    /// <summary>Serves the fixture for every match id; <paramref name="failingTimelines"/> get a 500 on their timeline.</summary>
    private static Func<HttpRequestMessage, HttpResponseMessage> RiotResponder(
        string puuid, IReadOnlyList<string> matchIds, ISet<string> failingTimelines)
    {
        var matchJson = LoadFixture("match.json").Replace(FixturePuuid, puuid, StringComparison.Ordinal);
        var timelineJson = WithTimelineParticipants(LoadFixture("timeline.json").Replace(FixturePuuid, puuid, StringComparison.Ordinal), matchJson);
        return request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var (status, body) = path switch
            {
                _ when path.EndsWith("/ids") => (HttpStatusCode.OK, JsonSerializer.Serialize(matchIds)),
                _ when path.EndsWith("/timeline") && failingTimelines.Any(id => path.EndsWith($"{id}/timeline")) => (HttpStatusCode.InternalServerError, "{}"),
                _ when path.EndsWith("/timeline") => (HttpStatusCode.OK, timelineJson),
                _ => (HttpStatusCode.OK, matchJson),
            };
            return new HttpResponseMessage(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
        };
    }

    /// <summary>
    /// The analysis fixture's timeline omits <c>info.participants</c>, which the reconstructor doesn't read
    /// but Riot always sends and the ingestion DTO requires. Rebuilt from the match's participants.
    /// </summary>
    private static string WithTimelineParticipants(string timelineJson, string matchJson)
    {
        var timeline = JsonNode.Parse(timelineJson)!;
        var participants = new JsonArray(JsonNode.Parse(matchJson)!["info"]!["participants"]!.AsArray()
            .Select(p => (JsonNode)new JsonObject { ["participantId"] = p!["participantId"]!.GetValue<int>(), ["puuid"] = p["puuid"]!.GetValue<string>() })
            .ToArray());
        timeline["info"]!["participants"] = participants;
        return timeline.ToJsonString();
    }

    private (AnalysisRunJob Job, RecordingRunRepository Runs) BuildJob(
        ClarityDbContext dbContext, Func<HttpRequestMessage, HttpResponseMessage> responder, ITokenBucketLimiter limiter)
    {
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(new HttpClient(new FixtureHttpMessageHandler(responder))),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "na1", ContinentalRegion = "americas" }));
        var ingestion = new MatchIngestionJob(
            riotClient, new AccountRepository(dbContext), new MatchRepository(dbContext), new ParticipantRepository(dbContext),
            limiter, new MatchIngestionOptions(), new XunitLogger<MatchIngestionJob>(output));
        var runs = new RecordingRunRepository(new AnalysisRunRepository(dbContext));
        var job = new AnalysisRunJob(
            runs,
            new AccountRepository(dbContext),
            ingestion,
            new MatchRepository(dbContext),
            WorkerTestServices.Orchestrator(dbContext),
            WorkerTestServices.ProfileCalculator(dbContext),
            WorkerTestServices.ChampionRecommendationCalculator(dbContext),
            new PlayerRepository(dbContext),
            dbContext,
            new PostgresAdvisoryLock(dbContext),
            TimeProvider.System,
            new XunitLogger<AnalysisRunJob>(output));
        return (job, runs);
    }

    private static string[] NewMatchIds(int count) => Enumerable.Range(0, count).Select(_ => $"NA1_{Guid.CreateVersion7()}").ToArray();

    [Fact]
    public async Task TwentyMatchSync_WalksEveryState_AnalyzesAllMatches_UnderTheDevKeyLimiter()
    {
        var (playerId, account) = await SeedAccountAsync();
        var run = await SeedRunAsync(playerId, account.Id, 20);
        var matchIds = NewMatchIds(20);
        var limiter = new TokenBucketLimiter(new RateLimiterOptions(), new SystemClock());

        await using var dbContext = fixture.CreateDbContext();
        var (job, runs) = BuildJob(dbContext, RiotResponder(account.Puuid, matchIds, new HashSet<string>()), limiter);

        var stopwatch = Stopwatch.StartNew();
        await job.ExecuteAsync(run.Id, CancellationToken.None);
        stopwatch.Stop();
        output.WriteLine($"20-match sync against the fixture fakes: {stopwatch.Elapsed.TotalSeconds:F2}s");

        Assert.Equal(
            [
                (AnalysisRunStatus.Queued, null),
                (AnalysisRunStatus.Fetching, AnalysisRunStep.FetchingMatchList),
                (AnalysisRunStatus.Fetching, AnalysisRunStep.FetchingMatches),
                (AnalysisRunStatus.Analyzing, AnalysisRunStep.AnalyzingMatches),
                (AnalysisRunStatus.Analyzing, AnalysisRunStep.ComputingProfile),
                (AnalysisRunStatus.Analyzing, AnalysisRunStep.ComputingPatterns),
                (AnalysisRunStatus.Analyzing, AnalysisRunStep.ComputingChampionRecommendations),
                (AnalysisRunStatus.Completed, null),
            ],
            runs.Transitions);

        await using var readContext = fixture.CreateDbContext();
        var stored = (await new AnalysisRunRepository(readContext).GetByIdAsync(run.Id))!;
        Assert.Equal((20, 20, 0, 20, 20, 0), (stored.MatchesTotal!.Value, stored.MatchesFetched, stored.MatchesSkipped, stored.MatchesToAnalyze!.Value, stored.MatchesAnalyzed, stored.MatchesFailed));
        Assert.Empty(stored.Failures);
        Assert.True(await readContext.DecisionPoints.AnyAsync(d => readContext.Participants.Any(p => p.Id == d.ParticipantId && p.AccountId == account.Id)));
        Assert.NotNull(await new PlayerProfileRepository(readContext).GetByPlayerIdAsync(playerId));
    }

    [Fact]
    public async Task OneMatchFailsAtRiot_RunEndsPartiallyCompleted_AndTheNextSyncPicksItUp()
    {
        var (playerId, account) = await SeedAccountAsync();
        var matchIds = NewMatchIds(3);
        var noLimit = new TokenBucketLimiter(new RateLimiterOptions { AppShortWindowCapacity = 1000, AppLongWindowCapacity = 1000 }, new SystemClock());

        var first = await SeedRunAsync(playerId, account.Id, 3);
        await using (var dbContext = fixture.CreateDbContext())
        {
            var (job, _) = BuildJob(dbContext, RiotResponder(account.Puuid, matchIds, new HashSet<string> { matchIds[1] }), noLimit);
            await job.ExecuteAsync(first.Id, CancellationToken.None);
        }

        await using (var readContext = fixture.CreateDbContext())
        {
            var stored = (await new AnalysisRunRepository(readContext).GetByIdAsync(first.Id))!;
            Assert.Equal(AnalysisRunStatus.PartiallyCompleted, stored.Status);
            Assert.Equal((3, 2, 2, 2, 1), (stored.MatchesTotal!.Value, stored.MatchesFetched, stored.MatchesToAnalyze!.Value, stored.MatchesAnalyzed, stored.MatchesFailed));
            Assert.Equal([new AnalysisRunFailure(AnalysisRunFailureStage.FetchMatch, matchIds[1])], stored.Failures);
            Assert.False(await readContext.Matches.AnyAsync(m => m.RiotMatchId == matchIds[1]));
        }

        var second = await SeedRunAsync(playerId, account.Id, 3);
        await using (var dbContext = fixture.CreateDbContext())
        {
            var (job, _) = BuildJob(dbContext, RiotResponder(account.Puuid, matchIds, new HashSet<string>()), noLimit);
            await job.ExecuteAsync(second.Id, CancellationToken.None);
        }

        await using (var readContext = fixture.CreateDbContext())
        {
            var stored = (await new AnalysisRunRepository(readContext).GetByIdAsync(second.Id))!;
            Assert.Equal(AnalysisRunStatus.Completed, stored.Status);
            Assert.Equal((3, 3, 1, 1), (stored.MatchesTotal!.Value, stored.MatchesFetched, stored.MatchesToAnalyze!.Value, stored.MatchesAnalyzed));
        }
    }
}

/// <summary>Sends job and ingestion logs to the test output, so a failing run shows why.</summary>
internal sealed class XunitLogger<T>(ITestOutputHelper output) : Microsoft.Extensions.Logging.ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
    public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        output.WriteLine(exception is null ? formatter(state, exception) : $"{formatter(state, exception)} {exception}");
}
