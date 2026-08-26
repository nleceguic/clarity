using Clarity.Ingestion.RateLimiting;

namespace Clarity.Ingestion.Tests.RateLimiting;

/// <summary>
/// Deterministic, no-real-delay clock. Delay() never actually waits wall-clock time — it
/// registers the waiter and only completes once the test calls Advance() far enough. This is
/// what lets TokenBucketLimiterTests assert exact refill timing without a slow/flaky test suite.
/// </summary>
internal sealed class FakeClock : IClock
{
    private readonly List<(DateTimeOffset DueAt, TaskCompletionSource Tcs)> _waiters = [];

    public DateTimeOffset UtcNow { get; private set; } = DateTimeOffset.UnixEpoch;

    public Task Delay(TimeSpan duration, CancellationToken cancellationToken = default)
    {
        if (duration <= TimeSpan.Zero)
        {
            return Task.CompletedTask;
        }

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiters.Add((UtcNow + duration, tcs));
        return tcs.Task;
    }

    public void Advance(TimeSpan by)
    {
        UtcNow += by;
        foreach (var (dueAt, tcs) in _waiters.Where(w => w.DueAt <= UtcNow).ToList())
        {
            tcs.TrySetResult();
            _waiters.RemoveAll(w => w.Tcs == tcs);
        }
    }
}
