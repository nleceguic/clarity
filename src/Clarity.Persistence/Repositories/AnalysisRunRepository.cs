using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Clarity.Persistence.Repositories;

public interface IAnalysisRunRepository
{
    Task<AnalysisRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The account's Queued/Fetching/Analyzing run, if any.</summary>
    Task<AnalysisRun?> GetActiveForAccountAsync(Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>The player's active Recompute run, if any.</summary>
    Task<AnalysisRun?> GetActiveRecomputeForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default);

    /// <summary>Inserts the run. Returns false, inserting nothing, when another active run already holds its scope.</summary>
    Task<bool> TryAddAsync(AnalysisRun run, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes every mutable field of <paramref name="run"/>, but only while the stored run is still active.
    /// Returns false when it is not (it ended, or a newer request marked it interrupted): the caller must stop.
    /// </summary>
    Task<bool> SaveProgressAsync(AnalysisRun run, CancellationToken cancellationToken = default);

    /// <summary>Ends an active run as Failed. Returns false if it was no longer active.</summary>
    Task<bool> MarkFailedAsync(Guid id, AnalysisRunErrorCode errorCode, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
}

/// <summary>
/// Writes go through <c>ExecuteUpdate</c> rather than the change tracker, so a run's progress is saved
/// even after the analysis stages clear the shared <see cref="ClarityDbContext"/>'s tracker on failure.
/// </summary>
public sealed class AnalysisRunRepository(ClarityDbContext dbContext) : IAnalysisRunRepository
{
    public Task<AnalysisRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.AnalysisRuns.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<AnalysisRun?> GetActiveForAccountAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        Active().SingleOrDefaultAsync(r => r.AccountId == accountId, cancellationToken);

    public Task<AnalysisRun?> GetActiveRecomputeForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        Active().SingleOrDefaultAsync(r => r.PlayerId == playerId && r.Kind == AnalysisRunKind.Recompute, cancellationToken);

    public async Task<bool> TryAddAsync(AnalysisRun run, CancellationToken cancellationToken = default)
    {
        dbContext.AnalysisRuns.Add(run);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: AnalysisRunConfiguration.OneActiveRunPerAccountIndex or AnalysisRunConfiguration.OneActiveRecomputePerPlayerIndex,
        })
        {
            return false;
        }
        finally
        {
            dbContext.Entry(run).State = EntityState.Detached;
        }
    }

    public async Task<bool> SaveProgressAsync(AnalysisRun run, CancellationToken cancellationToken = default)
    {
        var updated = await Active()
            .Where(r => r.Id == run.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, run.Status)
                .SetProperty(r => r.CurrentStep, run.CurrentStep)
                .SetProperty(r => r.MatchesTotal, run.MatchesTotal)
                .SetProperty(r => r.MatchesFetched, run.MatchesFetched)
                .SetProperty(r => r.MatchesSkipped, run.MatchesSkipped)
                .SetProperty(r => r.MatchesToAnalyze, run.MatchesToAnalyze)
                .SetProperty(r => r.MatchesAnalyzed, run.MatchesAnalyzed)
                .SetProperty(r => r.MatchesFailed, run.MatchesFailed)
                .SetProperty(r => r.Failures, run.Failures)
                .SetProperty(r => r.ErrorCode, run.ErrorCode)
                .SetProperty(r => r.StartedAtUtc, run.StartedAtUtc)
                .SetProperty(r => r.UpdatedAtUtc, run.UpdatedAtUtc)
                .SetProperty(r => r.CompletedAtUtc, run.CompletedAtUtc),
                cancellationToken);
        return updated == 1;
    }

    public async Task<bool> MarkFailedAsync(
        Guid id, AnalysisRunErrorCode errorCode, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        var updated = await Active()
            .Where(r => r.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, AnalysisRunStatus.Failed)
                .SetProperty(r => r.CurrentStep, (AnalysisRunStep?)null)
                .SetProperty(r => r.ErrorCode, errorCode)
                .SetProperty(r => r.UpdatedAtUtc, nowUtc)
                .SetProperty(r => r.CompletedAtUtc, nowUtc),
                cancellationToken);
        return updated == 1;
    }

    private IQueryable<AnalysisRun> Active() =>
        dbContext.AnalysisRuns.AsNoTracking().Where(r =>
            r.Status == AnalysisRunStatus.Queued || r.Status == AnalysisRunStatus.Fetching || r.Status == AnalysisRunStatus.Analyzing);
}
