namespace Clarity.Ingestion.RateLimiting;

/// <summary>
/// One instance = one app-wide bucket + one method-scoped bucket, both gating every call
/// (Spec §8.3's dual app/method limiting). This phase wires exactly one instance for Match-V5 +
/// Timeline calls; Account-V1/Summoner-V4/League-V4 (Phase 5) deliberately still go unlimited —
/// out of scope here, see the Phase 6 prompt's explicit note.
/// </summary>
public interface ITokenBucketLimiter
{
    /// <summary>Asynchronously waits (never busy-polls) until both buckets have a token, then consumes one from each.</summary>
    Task WaitForSlotAsync(CancellationToken cancellationToken = default);

    /// <summary>Riot said 429 — corrects both buckets' state so the next WaitForSlotAsync call actually waits, instead of immediately re-hitting the limit.</summary>
    void ReportRateLimited(TimeSpan? retryAfter);
}
