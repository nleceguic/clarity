namespace Clarity.Ingestion.RateLimiting;

/// <summary>
/// Defaults verified against the Riot Developer Portal (developer.riotgames.com/docs/portal,
/// checked 2026-08-25). A personal/development API key enforces TWO simultaneous app-wide
/// windows per region — 20 requests/1s AND 100 requests/120s — matching the actual
/// X-App-Rate-Limit header format Riot returns ("20:1,100:120", comma-separated calls:seconds
/// pairs). Both windows are modeled as separate buckets that must independently have room,
/// rather than collapsed into one. A single collapsed bucket (capacity from the short window,
/// refill rate from the long window) is never unsafe — it still stays within the long window's
/// own worst-case bound — but it refills far slower than Riot's real short window does (the long
/// window's 0.833 tokens/s vs the real 20 tokens/s), so it needlessly throttles bursts well below
/// what Riot actually grants. Modeling both windows separately lets Clarity use the full burst
/// allowance Riot documents instead of an artificially slow approximation of it.
/// The Match-V5 method bucket has no published personal-key number — Riot's own guidance is
/// "you should not hard-code throttle or rate limit values, as rate limits can change at any
/// time" (developer.riotgames.com/docs/portal) and recommends deriving them from response
/// headers instead. Absent that (out of this phase's scope — Phase 4's IRiotApiClient doesn't
/// surface X-Method-Rate-Limit), the default here follows hextechdocs.dev's illustrative
/// match-endpoint figure (500 requests/10s) as the best-available approximation — still not
/// authoritative, worth re-deriving from live headers before production traffic.
/// </summary>
public sealed class RateLimiterOptions
{
    public double AppShortWindowCapacity { get; set; } = 20;
    public double AppShortWindowRefillPerSecond { get; set; } = 20.0 / 1.0;

    public double AppLongWindowCapacity { get; set; } = 100;
    public double AppLongWindowRefillPerSecond { get; set; } = 100.0 / 120.0;

    public double MatchBucketCapacity { get; set; } = 500;
    public double MatchBucketRefillPerSecond { get; set; } = 500.0 / 10.0;

    /// <summary>
    /// Used when Riot returns 429 without a Retry-After header. Riot doesn't publish a specific
    /// fallback value for this case; 1 second matches the tightest documented window granularity
    /// as a conservative default.
    /// </summary>
    public TimeSpan DefaultRetryAfter { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Callers beyond this queue depth fail fast with <see cref="RateLimiterQueueFullException"/>
    /// instead of growing the wait queue unboundedly. Purely an internal safety valve — Riot's
    /// API has no concept of this, nothing to verify it against.
    /// </summary>
    public int MaxQueueDepth { get; set; } = 200;

    /// <summary>
    /// The API (account linking) and the Worker (match ingestion) each run their own in-process limiter
    /// against the same Riot key, so the key's app-wide budget is split between them instead of both
    /// assuming all of it. The defaults above are the whole key; these are the two shares.
    /// </summary>
    public static RateLimiterOptions WorkerShare() => new()
    {
        AppShortWindowCapacity = 16,
        AppShortWindowRefillPerSecond = 16.0 / 1.0,
        AppLongWindowCapacity = 90,
        AppLongWindowRefillPerSecond = 90.0 / 120.0,
    };

    /// <inheritdoc cref="WorkerShare"/>
    /// <remarks>A link makes three calls, so this is three links per second and about three per two minutes sustained.</remarks>
    public static RateLimiterOptions AccountLinkingShare() => new()
    {
        AppShortWindowCapacity = 4,
        AppShortWindowRefillPerSecond = 4.0 / 1.0,
        AppLongWindowCapacity = 10,
        AppLongWindowRefillPerSecond = 10.0 / 120.0,
        MaxQueueDepth = 10,
    };
}
