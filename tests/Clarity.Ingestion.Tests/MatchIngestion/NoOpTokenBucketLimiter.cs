using Clarity.Ingestion.RateLimiting;

namespace Clarity.Ingestion.Tests.MatchIngestion;

/// <summary>Always-available limiter — isolates MatchIngestionJob's own logic from TokenBucketLimiter's timing behavior, which has its own dedicated unit tests.</summary>
internal sealed class NoOpTokenBucketLimiter : ITokenBucketLimiter
{
    public int ReportRateLimitedCallCount { get; private set; }

    public int WaitForSlotCallCount { get; private set; }

    public Task WaitForSlotAsync(CancellationToken cancellationToken = default)
    {
        WaitForSlotCallCount++;
        return Task.CompletedTask;
    }

    public void ReportRateLimited(TimeSpan? retryAfter) => ReportRateLimitedCallCount++;
}
