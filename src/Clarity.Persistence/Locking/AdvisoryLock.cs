using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Locking;

/// <summary>
/// Serializes work that several processes can start on the same row set (the hourly ingestion job,
/// analysis runs, two syncs for the same player) and whose "already done?" check is not atomic.
/// </summary>
public interface IAdvisoryLock
{
    /// <summary>Waits until no other session holds <paramref name="key"/>, then holds it until the returned handle is disposed.</summary>
    Task<IAsyncDisposable> AcquireAsync(string key, CancellationToken cancellationToken = default);
}

public static class AdvisoryLockKeys
{
    /// <summary>Held while a match is reconstructed and its knowledge and decision rows are written.</summary>
    public static string MatchAnalysis(Guid matchId) => $"analysis:match:{matchId}";

    /// <summary>Held while a player's profile, patterns and champion recommendations are recomputed.</summary>
    public static string PlayerAggregates(Guid playerId) => $"analysis:player:{playerId}";
}

/// <summary>
/// Postgres session-level advisory lock on the DbContext's connection, which stays open while the lock
/// is held. Re-entrant within the same DbContext, as Postgres advisory locks are within a session. If
/// the connection drops, Postgres releases the lock with it.
/// </summary>
public sealed class PostgresAdvisoryLock(ClarityDbContext dbContext) : IAdvisoryLock
{
    public async Task<IAsyncDisposable> AcquireAsync(string key, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"select pg_advisory_lock(hashtextextended({key}, 0))", cancellationToken);
        }
        catch
        {
            await dbContext.Database.CloseConnectionAsync();
            throw;
        }

        return new Handle(dbContext, key);
    }

    private sealed class Handle(ClarityDbContext dbContext, string key) : IAsyncDisposable
    {
        private bool released;

        public async ValueTask DisposeAsync()
        {
            if (released)
            {
                return;
            }

            released = true;
            try
            {
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"select pg_advisory_unlock(hashtextextended({key}, 0))", CancellationToken.None);
            }
            finally
            {
                await dbContext.Database.CloseConnectionAsync();
            }
        }
    }
}
