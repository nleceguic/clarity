using System.Net;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RiotApi;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Clarity.Worker.IntegrationTests.Jobs;

/// <summary>Unit tests: every collaborator is a fake; the DbContext is never connected (only its change tracker is cleared).</summary>
public sealed class AnalysisRunJobTests
{
    private static readonly Guid PlayerId = Guid.CreateVersion7();
    private static readonly Guid AccountId = Guid.CreateVersion7();

    private readonly InMemoryAnalysisRunRepository runs = new();
    private readonly FakeAccountRepository accounts = new();
    private readonly FakeProfileCalculator profile = new();
    private readonly FakeChampionRecommendationCalculator champions = new();
    private readonly NoOpAdvisoryLock advisoryLock = new();

    public AnalysisRunJobTests()
    {
        accounts.Accounts.Add(new Account
        {
            Id = AccountId,
            PlayerId = PlayerId,
            Puuid = "job-test-puuid",
            RiotGameName = "Faded Sky",
            RiotTagLine = "EUW",
            Region = "euw1",
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        });
    }

    private AnalysisRun SeedRun(AnalysisRunKind kind = AnalysisRunKind.Sync, AnalysisRunStatus status = AnalysisRunStatus.Queued, Guid? accountId = null)
    {
        var run = new AnalysisRun
        {
            Id = Guid.CreateVersion7(),
            PlayerId = PlayerId,
            AccountId = kind == AnalysisRunKind.Sync ? accountId ?? AccountId : null,
            Kind = kind,
            RequestedMatchCount = kind == AnalysisRunKind.Sync ? 20 : 0,
            Status = status,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow,
        };
        runs.Seed(run);
        return run;
    }

    private AnalysisRunJob BuildJob(ScriptedMatchIngestionJob ingestion, FakePendingMatchRepository matches, FakeOrchestrator orchestrator) => new(
        runs,
        accounts,
        ingestion,
        matches,
        orchestrator,
        profile,
        champions,
        new FakePlayerRepository("es"),
        new ClarityDbContext(new DbContextOptionsBuilder<ClarityDbContext>().UseNpgsql("Host=unused").Options),
        advisoryLock,
        TimeProvider.System,
        NullLogger<AnalysisRunJob>.Instance);

    private static PendingAnalysisMatch Pending(string riotMatchId) => new(Guid.CreateVersion7(), riotMatchId);

    [Fact]
    public async Task Sync_HappyPath_WalksEveryStatusAndStep_AndEndsCompleted()
    {
        var run = SeedRun();
        var ingestion = new ScriptedMatchIngestionJob
        {
            AlreadyStored = 1,
            NewMatches = [("EUW1_1", MatchFetchOutcome.Stored), ("EUW1_2", MatchFetchOutcome.SkippedNotRanked)],
        };
        var matches = new FakePendingMatchRepository { Pending = [Pending("EUW1_0"), Pending("EUW1_1")] };
        var orchestrator = new FakeOrchestrator();

        await BuildJob(ingestion, matches, orchestrator).ExecuteAsync(run.Id, CancellationToken.None);

        Assert.Equal(
            [
                new RunSnapshot(AnalysisRunStatus.Queued, null, null, 0, 0, null, 0, 0),
                new RunSnapshot(AnalysisRunStatus.Fetching, AnalysisRunStep.FetchingMatchList, null, 0, 0, null, 0, 0),
                new RunSnapshot(AnalysisRunStatus.Fetching, AnalysisRunStep.FetchingMatches, 3, 1, 0, null, 0, 0),
                new RunSnapshot(AnalysisRunStatus.Fetching, AnalysisRunStep.FetchingMatches, 3, 2, 0, null, 0, 0),
                new RunSnapshot(AnalysisRunStatus.Fetching, AnalysisRunStep.FetchingMatches, 3, 2, 1, null, 0, 0),
                new RunSnapshot(AnalysisRunStatus.Analyzing, AnalysisRunStep.AnalyzingMatches, 3, 2, 1, null, 0, 0),
                new RunSnapshot(AnalysisRunStatus.Analyzing, AnalysisRunStep.AnalyzingMatches, 3, 2, 1, 2, 0, 0),
                new RunSnapshot(AnalysisRunStatus.Analyzing, AnalysisRunStep.AnalyzingMatches, 3, 2, 1, 2, 1, 0),
                new RunSnapshot(AnalysisRunStatus.Analyzing, AnalysisRunStep.AnalyzingMatches, 3, 2, 1, 2, 2, 0),
                new RunSnapshot(AnalysisRunStatus.Analyzing, AnalysisRunStep.ComputingProfile, 3, 2, 1, 2, 2, 0),
                new RunSnapshot(AnalysisRunStatus.Analyzing, AnalysisRunStep.ComputingPatterns, 3, 2, 1, 2, 2, 0),
                new RunSnapshot(AnalysisRunStatus.Analyzing, AnalysisRunStep.ComputingChampionRecommendations, 3, 2, 1, 2, 2, 0),
                new RunSnapshot(AnalysisRunStatus.Completed, null, 3, 2, 1, 2, 2, 0),
            ],
            runs.Snapshots);
        Assert.Equal([(AccountId, 20)], ingestion.Calls);
        Assert.Equal([AccountId], Assert.Single(matches.RequestedAccountIds));
        Assert.Equal([PlayerId], profile.Calls);
        Assert.Equal([PlayerId], orchestrator.PatternPlayerIds);
        Assert.Equal([(PlayerId, "es")], champions.Calls);

        var stored = runs.Stored(run.Id);
        Assert.Empty(stored.Failures);
        Assert.Null(stored.ErrorCode);
        Assert.NotNull(stored.StartedAtUtc);
        Assert.NotNull(stored.CompletedAtUtc);
    }

    [Fact]
    public async Task Sync_OneMatchFailsToFetchAndAnotherToAnalyze_ContinuesAndEndsPartiallyCompleted()
    {
        var run = SeedRun();
        var failingAnalysis = Pending("EUW1_3");
        var ingestion = new ScriptedMatchIngestionJob
        {
            NewMatches = [("EUW1_1", MatchFetchOutcome.Stored), ("EUW1_2", MatchFetchOutcome.Failed), ("EUW1_3", MatchFetchOutcome.Stored)],
        };
        var matches = new FakePendingMatchRepository { Pending = [Pending("EUW1_1"), failingAnalysis] };
        var orchestrator = new FakeOrchestrator { FailingMatchIds = [failingAnalysis.MatchId] };

        await BuildJob(ingestion, matches, orchestrator).ExecuteAsync(run.Id, CancellationToken.None);

        var stored = runs.Stored(run.Id);
        Assert.Equal(AnalysisRunStatus.PartiallyCompleted, stored.Status);
        Assert.Equal((3, 2, 2, 1, 2), (stored.MatchesTotal!.Value, stored.MatchesFetched, stored.MatchesToAnalyze!.Value, stored.MatchesAnalyzed, stored.MatchesFailed));
        Assert.Equal(
            [new AnalysisRunFailure(AnalysisRunFailureStage.FetchMatch, "EUW1_2"), new AnalysisRunFailure(AnalysisRunFailureStage.AnalyzeMatch, "EUW1_3")],
            stored.Failures);
        Assert.Null(stored.ErrorCode);
        Assert.Single(champions.Calls);
    }

    [Fact]
    public async Task Sync_PatternStepFails_StillComputesChampionRecommendations_AndEndsPartiallyCompleted()
    {
        var run = SeedRun();
        var ingestion = new ScriptedMatchIngestionJob { NewMatches = [("EUW1_1", MatchFetchOutcome.Stored)] };
        var matches = new FakePendingMatchRepository { Pending = [Pending("EUW1_1")] };

        await BuildJob(ingestion, matches, new FakeOrchestrator { FailPatterns = true }).ExecuteAsync(run.Id, CancellationToken.None);

        var stored = runs.Stored(run.Id);
        Assert.Equal(AnalysisRunStatus.PartiallyCompleted, stored.Status);
        Assert.Equal(0, stored.MatchesFailed);
        Assert.Equal([new AnalysisRunFailure(AnalysisRunFailureStage.Patterns, null)], stored.Failures);
        Assert.Single(champions.Calls);
    }

    [Fact]
    public async Task Sync_EveryMatchFails_EndsFailedWithAllMatchesFailed_AndSkipsPlayerSteps()
    {
        var run = SeedRun();
        var ingestion = new ScriptedMatchIngestionJob { NewMatches = [("EUW1_1", MatchFetchOutcome.Failed), ("EUW1_2", MatchFetchOutcome.Failed)] };

        await BuildJob(ingestion, new FakePendingMatchRepository(), new FakeOrchestrator()).ExecuteAsync(run.Id, CancellationToken.None);

        var stored = runs.Stored(run.Id);
        Assert.Equal((AnalysisRunStatus.Failed, AnalysisRunErrorCode.AllMatchesFailed), (stored.Status, stored.ErrorCode));
        Assert.Equal(2, stored.MatchesFailed);
        Assert.Empty(profile.Calls);
    }

    [Fact]
    public async Task Sync_NothingNewToAnalyze_EndsCompletedWithoutRecomputingPlayerAggregates()
    {
        var run = SeedRun();
        var ingestion = new ScriptedMatchIngestionJob { AlreadyStored = 20 };

        await BuildJob(ingestion, new FakePendingMatchRepository(), new FakeOrchestrator()).ExecuteAsync(run.Id, CancellationToken.None);

        var stored = runs.Stored(run.Id);
        Assert.Equal(AnalysisRunStatus.Completed, stored.Status);
        Assert.Equal((20, 20, 0), (stored.MatchesTotal!.Value, stored.MatchesFetched, stored.MatchesToAnalyze!.Value));
        Assert.Empty(profile.Calls);
        Assert.Empty(champions.Calls);
    }

    [Theory]
    [InlineData(typeof(RiotApiUnexpectedStatusException), AnalysisRunErrorCode.RiotApiUnavailable)]
    [InlineData(typeof(HttpRequestException), AnalysisRunErrorCode.RiotApiUnavailable)]
    [InlineData(typeof(MatchIngestionException), AnalysisRunErrorCode.RiotDataUnreadable)]
    [InlineData(typeof(InvalidOperationException), AnalysisRunErrorCode.Internal)]
    public async Task Sync_MatchListCannotBeFetched_EndsFailedWithAClassifiedErrorCode(Type exceptionType, AnalysisRunErrorCode expected)
    {
        var run = SeedRun();
        Exception exception = exceptionType == typeof(RiotApiUnexpectedStatusException)
            ? new RiotApiUnexpectedStatusException(HttpStatusCode.ServiceUnavailable, new Uri("https://europe.api.riotgames.com/ids"))
            : (Exception)Activator.CreateInstance(exceptionType, "simulated")!;
        var ingestion = new ScriptedMatchIngestionJob { ThrowBeforeList = exception };

        await BuildJob(ingestion, new FakePendingMatchRepository(), new FakeOrchestrator()).ExecuteAsync(run.Id, CancellationToken.None);

        var stored = runs.Stored(run.Id);
        Assert.Equal((AnalysisRunStatus.Failed, expected), (stored.Status, stored.ErrorCode));
        Assert.NotNull(stored.CompletedAtUtc);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Sync_RiotRejectsTheApiKey_EndsFailedWithRiotApiKeyRejected(HttpStatusCode riotStatus)
    {
        var run = SeedRun();
        var ingestion = new ScriptedMatchIngestionJob
        {
            ThrowBeforeList = new RiotApiUnexpectedStatusException(riotStatus, new Uri("https://europe.api.riotgames.com/ids")),
        };

        await BuildJob(ingestion, new FakePendingMatchRepository(), new FakeOrchestrator()).ExecuteAsync(run.Id, CancellationToken.None);

        var stored = runs.Stored(run.Id);
        Assert.Equal((AnalysisRunStatus.Failed, AnalysisRunErrorCode.RiotApiKeyRejected), (stored.Status, stored.ErrorCode));
    }

    [Fact]
    public async Task Recompute_HoldsThePlayersAggregatesLock_ForThePlayerSteps()
    {
        var run = SeedRun(AnalysisRunKind.Recompute);

        await BuildJob(new ScriptedMatchIngestionJob(), new FakePendingMatchRepository(), new FakeOrchestrator()).ExecuteAsync(run.Id, CancellationToken.None);

        Assert.Equal([Clarity.Persistence.Locking.AdvisoryLockKeys.PlayerAggregates(PlayerId)], advisoryLock.Acquired);
    }

    [Fact]
    public async Task Sync_AccountNoLongerExists_EndsFailedWithAccountNotFound()
    {
        var run = SeedRun(accountId: Guid.CreateVersion7());
        var ingestion = new ScriptedMatchIngestionJob();

        await BuildJob(ingestion, new FakePendingMatchRepository(), new FakeOrchestrator()).ExecuteAsync(run.Id, CancellationToken.None);

        Assert.Equal(AnalysisRunErrorCode.AccountNotFound, runs.Stored(run.Id).ErrorCode);
        Assert.Empty(ingestion.Calls);
    }

    [Fact]
    public async Task Recompute_SkipsFetching_AnalyzesPendingForEveryAccount_AndAlwaysRecomputesAggregates()
    {
        var run = SeedRun(AnalysisRunKind.Recompute);
        var ingestion = new ScriptedMatchIngestionJob();
        var matches = new FakePendingMatchRepository();

        await BuildJob(ingestion, matches, new FakeOrchestrator()).ExecuteAsync(run.Id, CancellationToken.None);

        var stored = runs.Stored(run.Id);
        Assert.Equal(AnalysisRunStatus.Completed, stored.Status);
        Assert.Null(stored.MatchesTotal);
        Assert.Empty(ingestion.Calls);
        Assert.DoesNotContain(runs.Snapshots, s => s.Status == AnalysisRunStatus.Fetching);
        Assert.Equal([AccountId], Assert.Single(matches.RequestedAccountIds));
        Assert.Equal([PlayerId], profile.Calls);
        Assert.Single(champions.Calls);
    }

    [Fact]
    public async Task RunAlreadyEnded_DoesNothing()
    {
        var run = SeedRun(status: AnalysisRunStatus.Completed);
        var ingestion = new ScriptedMatchIngestionJob();

        await BuildJob(ingestion, new FakePendingMatchRepository(), new FakeOrchestrator()).ExecuteAsync(run.Id, CancellationToken.None);

        Assert.Empty(runs.Snapshots);
        Assert.Empty(ingestion.Calls);
    }

    [Fact]
    public async Task RunEndedElsewhereMidway_StopsWithoutOverwritingIt()
    {
        var run = SeedRun();
        runs.EndRunAfterWrites = 3;
        var ingestion = new ScriptedMatchIngestionJob { NewMatches = [("EUW1_1", MatchFetchOutcome.Stored), ("EUW1_2", MatchFetchOutcome.Stored)] };
        var orchestrator = new FakeOrchestrator();

        await BuildJob(ingestion, new FakePendingMatchRepository { Pending = [Pending("EUW1_1")] }, orchestrator).ExecuteAsync(run.Id, CancellationToken.None);

        var stored = runs.Stored(run.Id);
        Assert.Equal((AnalysisRunStatus.Failed, AnalysisRunErrorCode.Interrupted), (stored.Status, stored.ErrorCode));
        Assert.Equal(3, runs.Snapshots.Count);
        Assert.Empty(orchestrator.AnalyzedMatchIds);
    }

    [Fact]
    public async Task WorkerShutdown_Rethrows_AndLeavesTheRunActiveForHangfireToResume()
    {
        var run = SeedRun();
        using var shutdown = new CancellationTokenSource();
        await shutdown.CancelAsync();
        var orchestrator = new FakeOrchestrator { ThrowOnAnalyze = new OperationCanceledException(shutdown.Token) };
        var matches = new FakePendingMatchRepository { Pending = [Pending("EUW1_1")] };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            BuildJob(new ScriptedMatchIngestionJob(), matches, orchestrator).ExecuteAsync(run.Id, shutdown.Token));

        Assert.True(runs.Stored(run.Id).IsActive);
    }
}
