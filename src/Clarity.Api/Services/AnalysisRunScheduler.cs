using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Ingestion.Runs;
using Clarity.Persistence.Repositories;
using Hangfire;

namespace Clarity.Api.Services;

/// <summary><paramref name="Created"/> is false when an already active run for the same scope was returned instead.</summary>
public sealed record AnalysisRunStart(AnalysisRun Run, bool Created);

public interface IAnalysisRunScheduler
{
    /// <summary>Starts a Sync run for the account, or returns its active one.</summary>
    Task<AnalysisRunStart> StartSyncAsync(Guid playerId, Guid accountId, int matchCount, CancellationToken cancellationToken = default);

    /// <summary>Starts a Recompute run for the player, or returns their active one.</summary>
    Task<AnalysisRunStart> StartRecomputeAsync(Guid playerId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Persists a Queued run and hands it to Clarity.Worker through Hangfire. Callers check ownership first.
/// An active run that has not reported progress for <see cref="StaleAfter"/> is assumed lost (its job
/// was dropped, or the worker died past Hangfire's retries): it is marked Interrupted and replaced, so a
/// lost job can never block an account for good. A live run writes progress after every match and step,
/// far more often than that.
/// </summary>
public sealed class AnalysisRunScheduler(
    IAnalysisRunRepository runRepository,
    IBackgroundJobClient backgroundJobClient,
    TimeProvider timeProvider,
    ILogger<AnalysisRunScheduler> logger) : IAnalysisRunScheduler
{
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(30);

    /// <summary>Two concurrent requests can both miss the active run and race to insert; the loser re-reads it.</summary>
    private const int MaxAttempts = 3;

    public Task<AnalysisRunStart> StartSyncAsync(Guid playerId, Guid accountId, int matchCount, CancellationToken cancellationToken = default) =>
        StartAsync(
            () => runRepository.GetActiveForAccountAsync(accountId, cancellationToken),
            now => NewRun(playerId, accountId, AnalysisRunKind.Sync, matchCount, now),
            cancellationToken);

    public Task<AnalysisRunStart> StartRecomputeAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        StartAsync(
            () => runRepository.GetActiveRecomputeForPlayerAsync(playerId, cancellationToken),
            now => NewRun(playerId, null, AnalysisRunKind.Recompute, 0, now),
            cancellationToken);

    private async Task<AnalysisRunStart> StartAsync(
        Func<Task<AnalysisRun?>> getActive, Func<DateTimeOffset, AnalysisRun> newRun, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var now = timeProvider.GetUtcNow();
            var active = await getActive();
            if (active is not null)
            {
                if (now - active.UpdatedAtUtc < StaleAfter)
                {
                    return new AnalysisRunStart(active, false);
                }

                logger.LogWarning(
                    "Analysis run {RunId} has reported no progress since {UpdatedAtUtc}; marking it interrupted and starting a new one.",
                    active.Id, active.UpdatedAtUtc);
                await runRepository.MarkFailedAsync(active.Id, AnalysisRunErrorCode.Interrupted, now, cancellationToken);
            }

            var run = newRun(now);
            if (await runRepository.TryAddAsync(run, cancellationToken))
            {
                await EnqueueAsync(run);
                return new AnalysisRunStart(run, true);
            }
        }

        throw new InvalidOperationException("Could not start or find an active analysis run after repeated insert conflicts.");
    }

    private async Task EnqueueAsync(AnalysisRun run)
    {
        try
        {
            backgroundJobClient.Enqueue<IAnalysisRunJob>(job => job.ExecuteAsync(run.Id, CancellationToken.None));
        }
        catch (Exception)
        {
            // Not left Queued: nothing would ever pick it up, and it would block the account until stale.
            await runRepository.MarkFailedAsync(run.Id, AnalysisRunErrorCode.EnqueueFailed, timeProvider.GetUtcNow(), CancellationToken.None);
            throw;
        }
    }

    private static AnalysisRun NewRun(Guid playerId, Guid? accountId, AnalysisRunKind kind, int matchCount, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        PlayerId = playerId,
        AccountId = accountId,
        Kind = kind,
        RequestedMatchCount = matchCount,
        Status = AnalysisRunStatus.Queued,
        CreatedAtUtc = now,
        UpdatedAtUtc = now,
    };
}
