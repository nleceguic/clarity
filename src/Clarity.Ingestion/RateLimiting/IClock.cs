namespace Clarity.Ingestion.RateLimiting;

/// <summary>
/// Time abstraction for <see cref="TokenBucketLimiter"/> — never call DateTimeOffset.UtcNow or
/// Task.Delay directly inside the limiter, so tests can simulate time passing without real waits.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }

    Task Delay(TimeSpan duration, CancellationToken cancellationToken = default);
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public Task Delay(TimeSpan duration, CancellationToken cancellationToken = default) =>
        duration <= TimeSpan.Zero ? Task.CompletedTask : Task.Delay(duration, cancellationToken);
}
