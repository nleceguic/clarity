using Clarity.Ingestion.MatchIngestion;
using Clarity.Persistence;
using Clarity.Worker.Analysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clarity.Worker.Jobs;

/// <summary>
/// Hangfire calls <see cref="RunForAllLinkedAccountsAsync"/> on the configured recurring
/// schedule. <see cref="TriggerIngestionForAccountAsync"/> is the on-demand entry point Phase 14
/// will call from POST /api/v1/accounts/{id}/ingest — not wired to any endpoint yet, exists so
/// there's something to call.
/// </summary>
public sealed class RecurringIngestionScheduler(
    ClarityDbContext dbContext, IMatchIngestionJob matchIngestionJob,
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
