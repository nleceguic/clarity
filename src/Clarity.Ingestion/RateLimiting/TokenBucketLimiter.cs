namespace Clarity.Ingestion.RateLimiting;

public sealed class TokenBucketLimiter : ITokenBucketLimiter
{
    private readonly IClock _clock;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly int _maxQueueDepth;
    private readonly TimeSpan _defaultRetryAfter;
    private readonly Window[] _windows;
    private int _waiting;

    public TokenBucketLimiter(RateLimiterOptions options, IClock clock)
    {
        _clock = clock;
        _maxQueueDepth = options.MaxQueueDepth;
        _defaultRetryAfter = options.DefaultRetryAfter;

        var now = clock.UtcNow;
        _windows =
        [
            new Window(options.AppShortWindowCapacity, options.AppShortWindowRefillPerSecond, now),
            new Window(options.AppLongWindowCapacity, options.AppLongWindowRefillPerSecond, now),
            new Window(options.MatchBucketCapacity, options.MatchBucketRefillPerSecond, now),
        ];
    }

    public async Task WaitForSlotAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Increment(ref _waiting) > _maxQueueDepth)
        {
            Interlocked.Decrement(ref _waiting);
            throw new RateLimiterQueueFullException(_maxQueueDepth);
        }

        try
        {
            while (true)
            {
                TimeSpan waitTime;
                await _gate.WaitAsync(cancellationToken);
                try
                {
                    var now = _clock.UtcNow;
                    foreach (var window in _windows)
                    {
                        window.Refill(now);
                    }

                    if (Array.TrueForAll(_windows, w => w.Tokens >= 1.0))
                    {
                        foreach (var window in _windows)
                        {
                            window.Consume();
                        }

                        return;
                    }

                    waitTime = TimeSpan.Zero;
                    foreach (var window in _windows)
                    {
                        var windowWait = window.TimeUntilNextToken(now);
                        if (windowWait > waitTime)
                        {
                            waitTime = windowWait;
                        }
                    }
                }
                finally
                {
                    _gate.Release();
                }

                await _clock.Delay(waitTime, cancellationToken);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _waiting);
        }
    }

    public void ReportRateLimited(TimeSpan? retryAfter)
    {
        var delay = retryAfter ?? _defaultRetryAfter;

        _gate.Wait();
        try
        {
            // Riot's X-Rate-Limit-Type header distinguishes "app" vs "method" vs "service", but
            // Phase 4's IRiotApiClient doesn't surface it — RiotApiResult<T>.RateLimited only
            // carries the Retry-After duration. Without knowing which limit was actually hit,
            // resetting every window is the only safe choice; resetting just one (as a previous
            // version of this code did, assuming it was always the method bucket) could leave an
            // exhausted app-wide window untouched and immediately re-trigger a 429 on retry.
            var resumeAt = _clock.UtcNow + delay;
            foreach (var window in _windows)
            {
                window.Reset(resumeAt);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed class Window
    {
        private readonly double _capacity;
        private readonly double _refillPerSecond;
        private DateTimeOffset _lastRefill;

        public Window(double capacity, double refillPerSecond, DateTimeOffset now)
        {
            _capacity = capacity;
            _refillPerSecond = refillPerSecond;
            _lastRefill = now;
            Tokens = capacity;
        }

        public double Tokens { get; private set; }

        public void Refill(DateTimeOffset now)
        {
            var elapsedSeconds = (now - _lastRefill).TotalSeconds;
            if (elapsedSeconds > 0)
            {
                Tokens = Math.Min(_capacity, Tokens + (elapsedSeconds * _refillPerSecond));
                _lastRefill = now;
            }
        }

        public void Consume() => Tokens -= 1.0;

        /// <summary>
        /// Time until this window has at least one token, from <paramref name="now"/>. Accounts
        /// for <see cref="_lastRefill"/> being in the future (set by <see cref="Reset"/>) — the
        /// naive "(1 - Tokens) / refillPerSecond" formula alone under-counts the wait in that
        /// case, since refill doesn't even start accruing until <see cref="_lastRefill"/>.
        /// </summary>
        public TimeSpan TimeUntilNextToken(DateTimeOffset now)
        {
            if (Tokens >= 1.0)
            {
                return TimeSpan.Zero;
            }

            var untilRefillStarts = _lastRefill > now ? _lastRefill - now : TimeSpan.Zero;
            var accrualWait = TimeSpan.FromSeconds((1.0 - Tokens) / _refillPerSecond);
            return untilRefillStarts + accrualWait;
        }

        public void Reset(DateTimeOffset resumeAt)
        {
            Tokens = 0;
            _lastRefill = resumeAt;
        }
    }
}
