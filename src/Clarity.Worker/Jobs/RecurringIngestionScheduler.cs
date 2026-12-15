using Clarity.Ingestion.MatchIngestion;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Analysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clarity.Worker.Jobs;

/// <summary>
/// Hangfire calls <see cref="RunForAllLinkedAccountsAsync"/> on the configured recurring
/// schedule: ingest for every linked account, analyze every match still pending analysis, then
/// recompute patterns. On-demand syncs (POST /api/v1/accounts/{id}/ingest, account linking) don't
/// come through here: they are <see cref="AnalysisRunJob"/> runs with persisted progress.
/// </summary>
public sealed class RecurringIngestionScheduler(
    ClarityDbContext dbContext, IMatchIngestionJob matchIngestionJob, IMatchRepository matchRepository,
    IAnalysisPipelineOrchestrator analysisPipelineOrchestrator, ILogger<RecurringIngestionScheduler> logger)
{
    public async Task RunForAllLinkedAccountsAsync(CancellationToken cancellationToken = default)
    {
        // IAccountRepository has no "get all" method, and Phase 6's constraints keep
        // AccountRepository.cs untouched this phase (Persistence changes are match-repository-
        // only) — querying the DbSet directly here is the pragmatic, non-invasive alternative.
        var accountIds = await dbContext.Accounts.Select(a => a.Id).ToListAsync(cancellationToken);

        foreach (var accountId in accountIds)
        {
            await TriggerIngestionForAccountAsync(accountId, cancellationToken: cancellationToken);
        }

        await AnalyzePendingMatchesAsync(cancellationToken);

        // Pattern Engine (Spec §16) coordination point: recompute once per finished batch, not
        // once per match ingested above — see AnalysisPipelineOrchestrator.RecomputePatternsForAllPlayersAsync.
        try
        {
            await analysisPipelineOrchestrator.RecomputePatternsForAllPlayersAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Pattern recomputation failed after the ingestion batch completed.");
        }
    }

    /// <summary>
    /// Analyzes every stored match that still has a participant not analyzed with the current engine
    /// versions: what this batch just ingested or linked, anything an earlier batch or analysis run left
    /// behind, and every match after an engine version change.
    /// Best-effort per match. Participants that already have analysis rows are left untouched by the
    /// pipeline, so re-analyzing a match only covers the missing ones.
    /// </summary>
    public async Task<int> AnalyzePendingMatchesAsync(CancellationToken cancellationToken = default)
    {
        var matchIds = await matchRepository.GetIdsWithUnanalyzedParticipantsAsync(CurrentAnalysisVersions.Value, cancellationToken);
        var analyzed = 0;

        foreach (var matchId in matchIds)
        {
            try
            {
                if (await analysisPipelineOrchestrator.ReconstructAndPersistAsync(matchId, cancellationToken))
                {
                    analyzed++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                dbContext.ChangeTracker.Clear();
                logger.LogError(ex, "Analysis failed for match {MatchId}; it stays pending for the next run.", matchId);
            }
        }

        logger.LogInformation("Analyzed {Analyzed} of {Pending} pending matches.", analyzed, matchIds.Count);
        return analyzed;
    }

    public async Task TriggerIngestionForAccountAsync(
        Guid accountId, int count = 20, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await matchIngestionJob.IngestRecentMatchesAsync(accountId, count, cancellationToken);
            logger.LogInformation(
                "Ingestion for account {AccountId}: {New} new, {AlreadyIngested} already known, " +
                "{SkippedNonRanked} non-ranked skipped, {SkippedNotFound} not-found skipped (of {Candidates} candidates).",
                accountId, result.NewMatchesIngested, result.AlreadyIngested,
                result.SkippedNonRanked, result.SkippedNotFound, result.CandidateMatchIds);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ingestion failed for account {AccountId}.", accountId);
        }
    }
}
