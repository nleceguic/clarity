using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.Runs;
using Clarity.Persistence;
using Clarity.Persistence.Locking;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Analysis;
using Clarity.Worker.Profile;
using Microsoft.Extensions.Logging;

namespace Clarity.Worker.Jobs;

/// <summary>
/// Executes one persisted <see cref="AnalysisRun"/> and writes its progress after every match and step:
/// fetch (Sync only) → analyze pending matches → player profile → patterns, root causes and prevention
/// rules → champion recommendations. A match that fails to fetch or analyze is recorded and skipped; a
/// failed player-level step is recorded and the next one still runs. Either ends the run as
/// PartiallyCompleted. The run fails only when it cannot start (account gone, match list unavailable),
/// or when every match it touched failed.
/// <para>
/// Hangfire re-runs the job after a worker shutdown. Re-execution restarts the run from its first
/// step with reset counters, which is safe: ingestion skips stored matches and analysis skips analyzed
/// participants.
/// </para>
/// </summary>
public sealed class AnalysisRunJob(
    IAnalysisRunRepository runRepository,
    IAccountRepository accountRepository,
    IMatchIngestionJob matchIngestionJob,
    IMatchRepository matchRepository,
    IAnalysisPipelineOrchestrator orchestrator,
    IPlayerProfileCalculator playerProfileCalculator,
    IChampionRecommendationCalculator championRecommendationCalculator,
    IPlayerRepository playerRepository,
    ClarityDbContext dbContext,
    IAdvisoryLock advisoryLock,
    TimeProvider timeProvider,
    ILogger<AnalysisRunJob> logger) : IAnalysisRunJob
{
    public async Task ExecuteAsync(Guid runId, CancellationToken cancellationToken)
    {
        var run = await runRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null || !run.IsActive)
        {
            logger.LogInformation("Analysis run {RunId} is missing or already ended ({Status}); nothing to do.", runId, run?.Status);
            return;
        }

        var progress = new RunProgress(run, runRepository, timeProvider);
        try
        {
            await ExecuteStepsAsync(run, progress, cancellationToken);
        }
        catch (RunNoLongerActiveException)
        {
            logger.LogWarning("Analysis run {RunId} ended elsewhere (probably marked interrupted); stopping.", runId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Worker shutdown: the run stays active and Hangfire re-runs the job on the next start.
            throw;
        }
        catch (Exception ex)
        {
            var errorCode = Classify(ex);
            logger.LogError(ex, "Analysis run {RunId} failed ({ErrorCode}).", runId, errorCode);
            await runRepository.MarkFailedAsync(runId, errorCode, timeProvider.GetUtcNow(), CancellationToken.None);
        }
    }

    private async Task ExecuteStepsAsync(AnalysisRun run, RunProgress progress, CancellationToken cancellationToken)
    {
        await progress.StartAsync(cancellationToken);

        IReadOnlyCollection<Guid> accountIds;
        if (run.Kind == AnalysisRunKind.Sync)
        {
            var account = await accountRepository.GetByIdAsync(run.AccountId!.Value, cancellationToken);
            if (account is null)
            {
                await progress.FailAsync(AnalysisRunErrorCode.AccountNotFound, cancellationToken);
                return;
            }

            accountIds = [account.Id];
            await progress.EnterAsync(AnalysisRunStatus.Fetching, AnalysisRunStep.FetchingMatchList, cancellationToken);
            await matchIngestionJob.IngestRecentMatchesAsync(account.Id, run.RequestedMatchCount, cancellationToken, progress);
        }
        else
        {
            accountIds = (await accountRepository.GetAllByPlayerIdAsync(run.PlayerId, cancellationToken)).Select(a => a.Id).ToList();
        }

        await progress.EnterAsync(AnalysisRunStatus.Analyzing, AnalysisRunStep.AnalyzingMatches, cancellationToken);
        var pending = await matchRepository.GetPendingAnalysisForAccountsAsync(accountIds, CurrentAnalysisVersions.Value, cancellationToken);
        await progress.SetMatchesToAnalyzeAsync(pending.Count, cancellationToken);

        foreach (var match in pending)
        {
            try
            {
                await orchestrator.ReconstructAndPersistAsync(match.MatchId, cancellationToken);
                await progress.MatchAnalyzedAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                dbContext.ChangeTracker.Clear();
                logger.LogError(ex, "Run {RunId}: analysis failed for match {RiotMatchId}; continuing.", run.Id, match.RiotMatchId);
                await progress.MatchFailedAsync(AnalysisRunFailureStage.AnalyzeMatch, match.RiotMatchId, cancellationToken);
            }
        }

        // A Sync that analyzed nothing new leaves the player's aggregates as they were, as before.
        if (run.MatchesAnalyzed > 0 || run.Kind == AnalysisRunKind.Recompute)
        {
            // Two syncs for two accounts of the same player, or a sync and the hourly job, would otherwise
            // recompute (and upsert) the same player's aggregates at once.
            await using var playerLock = await advisoryLock.AcquireAsync(AdvisoryLockKeys.PlayerAggregates(run.PlayerId), cancellationToken);
            await RunPlayerStepAsync(progress, AnalysisRunStep.ComputingProfile, AnalysisRunFailureStage.Profile,
                () => playerProfileCalculator.RecomputeAsync(run.PlayerId, cancellationToken), cancellationToken);
            await RunPlayerStepAsync(progress, AnalysisRunStep.ComputingPatterns, AnalysisRunFailureStage.Patterns,
                () => orchestrator.RecomputePatternsForPlayerAsync(run.PlayerId, cancellationToken), cancellationToken);
            await RunPlayerStepAsync(progress, AnalysisRunStep.ComputingChampionRecommendations, AnalysisRunFailureStage.ChampionRecommendations,
                async () =>
                {
                    var locale = await playerRepository.GetPreferredLocaleAsync(run.PlayerId, cancellationToken);
                    await championRecommendationCalculator.RecomputeAsync(run.PlayerId, locale, cancellationToken);
                }, cancellationToken);
        }

        await progress.FinishAsync(cancellationToken);
        logger.LogInformation(
            "Analysis run {RunId} ended {Status}: {Fetched}/{Total} matches available, {Analyzed}/{ToAnalyze} analyzed, {Failed} failed.",
            run.Id, run.Status, run.MatchesFetched, run.MatchesTotal, run.MatchesAnalyzed, run.MatchesToAnalyze, run.MatchesFailed);
    }

    private async Task RunPlayerStepAsync(
        RunProgress progress, AnalysisRunStep step, AnalysisRunFailureStage failureStage, Func<Task> action, CancellationToken cancellationToken)
    {
        await progress.EnterAsync(AnalysisRunStatus.Analyzing, step, cancellationToken);
        try
        {
            await action();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            dbContext.ChangeTracker.Clear();
            logger.LogError(ex, "Run {RunId}: step {Step} failed; continuing.", progress.RunId, step);
            await progress.StepFailedAsync(failureStage, cancellationToken);
        }
    }

    private static AnalysisRunErrorCode Classify(Exception ex) => ex switch
    {
        MatchIngestionException => AnalysisRunErrorCode.RiotDataUnreadable,
        RiotApiUnexpectedStatusException { IsApiKeyRejected: true } => AnalysisRunErrorCode.RiotApiKeyRejected,
        RiotApiUnexpectedStatusException or HttpRequestException or RateLimiterQueueFullException => AnalysisRunErrorCode.RiotApiUnavailable,
        OperationCanceledException => AnalysisRunErrorCode.RiotApiUnavailable, // an HTTP timeout, not a shutdown
        _ => AnalysisRunErrorCode.Internal,
    };

    private sealed class RunNoLongerActiveException() : Exception("The analysis run is no longer active.");

    /// <summary>Mutates the run in memory and persists it after every change; also the ingestion progress sink.</summary>
    private sealed class RunProgress(AnalysisRun run, IAnalysisRunRepository runRepository, TimeProvider timeProvider) : IMatchIngestionProgress
    {
        private readonly List<AnalysisRunFailure> failures = [];
        private int storedByThisRun;

        public Guid RunId => run.Id;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            run.StartedAtUtc = timeProvider.GetUtcNow();
            run.MatchesTotal = null;
            run.MatchesFetched = 0;
            run.MatchesSkipped = 0;
            run.MatchesToAnalyze = null;
            run.MatchesAnalyzed = 0;
            run.MatchesFailed = 0;
            run.Failures = [];
            run.ErrorCode = null;
            return SaveAsync(cancellationToken);
        }

        public Task EnterAsync(AnalysisRunStatus status, AnalysisRunStep step, CancellationToken cancellationToken)
        {
            run.Status = status;
            run.CurrentStep = step;
            return SaveAsync(cancellationToken);
        }

        public Task MatchListFetchedAsync(int candidateCount, int alreadyStoredCount, CancellationToken cancellationToken)
        {
            run.MatchesTotal = candidateCount;
            run.MatchesFetched = alreadyStoredCount;
            run.CurrentStep = AnalysisRunStep.FetchingMatches;
            return SaveAsync(cancellationToken);
        }

        public Task MatchProcessedAsync(string riotMatchId, MatchFetchOutcome outcome, CancellationToken cancellationToken)
        {
            switch (outcome)
            {
                case MatchFetchOutcome.Stored:
                    run.MatchesFetched++;
                    storedByThisRun++;
                    break;
                case MatchFetchOutcome.SkippedNotRanked or MatchFetchOutcome.SkippedNotFound:
                    run.MatchesSkipped++;
                    break;
                case MatchFetchOutcome.Failed:
                    return MatchFailedAsync(AnalysisRunFailureStage.FetchMatch, riotMatchId, cancellationToken);
            }

            return SaveAsync(cancellationToken);
        }

        public Task SetMatchesToAnalyzeAsync(int count, CancellationToken cancellationToken)
        {
            run.MatchesToAnalyze = count;
            return SaveAsync(cancellationToken);
        }

        public Task MatchAnalyzedAsync(CancellationToken cancellationToken)
        {
            run.MatchesAnalyzed++;
            return SaveAsync(cancellationToken);
        }

        public Task MatchFailedAsync(AnalysisRunFailureStage stage, string riotMatchId, CancellationToken cancellationToken)
        {
            run.MatchesFailed++;
            failures.Add(new AnalysisRunFailure(stage, riotMatchId));
            run.Failures = failures.ToList();
            return SaveAsync(cancellationToken);
        }

        public Task StepFailedAsync(AnalysisRunFailureStage stage, CancellationToken cancellationToken)
        {
            failures.Add(new AnalysisRunFailure(stage, null));
            run.Failures = failures.ToList();
            return SaveAsync(cancellationToken);
        }

        public Task FailAsync(AnalysisRunErrorCode errorCode, CancellationToken cancellationToken)
        {
            run.Status = AnalysisRunStatus.Failed;
            run.ErrorCode = errorCode;
            return EndAsync(cancellationToken);
        }

        public Task FinishAsync(CancellationToken cancellationToken)
        {
            if (failures.Count == 0)
            {
                run.Status = AnalysisRunStatus.Completed;
            }
            else if (run.MatchesFailed > 0 && storedByThisRun == 0 && run.MatchesAnalyzed == 0)
            {
                // Every match this run tried to fetch or analyze failed: nothing new to show.
                run.Status = AnalysisRunStatus.Failed;
                run.ErrorCode = AnalysisRunErrorCode.AllMatchesFailed;
            }
            else
            {
                run.Status = AnalysisRunStatus.PartiallyCompleted;
            }

            return EndAsync(cancellationToken);
        }

        private Task EndAsync(CancellationToken cancellationToken)
        {
            run.CurrentStep = null;
            run.CompletedAtUtc = timeProvider.GetUtcNow();
            return SaveAsync(cancellationToken);
        }

        private async Task SaveAsync(CancellationToken cancellationToken)
        {
            run.UpdatedAtUtc = timeProvider.GetUtcNow();
            if (!await runRepository.SaveProgressAsync(run, cancellationToken))
            {
                throw new RunNoLongerActiveException();
            }
        }
    }
}
