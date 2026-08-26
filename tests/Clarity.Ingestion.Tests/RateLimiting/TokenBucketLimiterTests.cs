using Clarity.Ingestion.RateLimiting;

namespace Clarity.Ingestion.Tests.RateLimiting;

public sealed class TokenBucketLimiterTests
{
    private static RateLimiterOptions Options(
        double appShortCapacity = 100, double appShortRefillPerSecond = 100,
        double appLongCapacity = 1000, double appLongRefillPerSecond = 1000,
        double matchCapacity = 100, double matchRefillPerSecond = 100,
        int maxQueueDepth = 10) => new()
        {
            AppShortWindowCapacity = appShortCapacity,
            AppShortWindowRefillPerSecond = appShortRefillPerSecond,
            AppLongWindowCapacity = appLongCapacity,
            AppLongWindowRefillPerSecond = appLongRefillPerSecond,
            MatchBucketCapacity = matchCapacity,
            MatchBucketRefillPerSecond = matchRefillPerSecond,
            MaxQueueDepth = maxQueueDepth,
        };

    [Fact]
    public async Task WaitForSlotAsync_TokensAvailable_CompletesImmediately()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(), clock);

        var task = limiter.WaitForSlotAsync();

        Assert.True(task.IsCompletedSuccessfully);
        await task;
    }

    [Fact]
    public async Task WaitForSlotAsync_AppShortWindowExhausted_WaitsExactlyUntilRefill()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(appShortCapacity: 1, appShortRefillPerSecond: 1), clock);
        await limiter.WaitForSlotAsync(); // drains the short window's single token

        var task = limiter.WaitForSlotAsync();
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromMilliseconds(999));
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromMilliseconds(2));
        await task; // refilled at exactly 1s for a 1 token/sec window
    }

    [Fact]
    public async Task WaitForSlotAsync_AppLongWindowExhausted_WaitsExactlyUntilRefill()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(appLongCapacity: 1, appLongRefillPerSecond: 1), clock);
        await limiter.WaitForSlotAsync(); // drains the long window's single token — short/match windows stay generous

        var task = limiter.WaitForSlotAsync();
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromMilliseconds(999));
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromMilliseconds(2));
        await task;
    }

    [Fact]
    public async Task WaitForSlotAsync_MethodBucketExhaustedButAppWindowsHaveRoom_StillBlocks()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(matchCapacity: 1, matchRefillPerSecond: 1), clock);
        await limiter.WaitForSlotAsync(); // drains the match bucket's single token; app windows stay generous

        var task = limiter.WaitForSlotAsync();
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromSeconds(1));
        await task;
    }

    [Fact]
    public async Task WaitForSlotAsync_AppWindowsExhaustedButMethodBucketHasRoom_StillBlocks()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(appShortCapacity: 1, appShortRefillPerSecond: 1), clock);
        await limiter.WaitForSlotAsync(); // drains the app short window's single token; match bucket stays generous

        var task = limiter.WaitForSlotAsync();
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromSeconds(1));
        await task;
    }

    [Fact]
    public async Task WaitForSlotAsync_ManyConcurrentRequests_AllCompleteAsTokensRefill()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(appShortCapacity: 2, appShortRefillPerSecond: 1), clock);

        var tasks = Enumerable.Range(0, 5).Select(_ => limiter.WaitForSlotAsync()).ToList();
        await Task.Yield();

        Assert.Equal(2, tasks.Count(t => t.IsCompleted)); // capacity=2 admitted immediately
        Assert.Equal(3, tasks.Count(t => !t.IsCompleted));

        clock.Advance(TimeSpan.FromSeconds(1));
        await Task.Yield();
        Assert.Equal(3, tasks.Count(t => t.IsCompleted));

        clock.Advance(TimeSpan.FromSeconds(2));
        await Task.WhenAll(tasks);
    }

    [Fact]
    public async Task WaitForSlotAsync_QueueDepthExceeded_ThrowsWithoutWaiting()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(appShortCapacity: 0, appShortRefillPerSecond: 0.0001, maxQueueDepth: 2), clock);

        _ = limiter.WaitForSlotAsync();
        _ = limiter.WaitForSlotAsync();

        await Assert.ThrowsAsync<RateLimiterQueueFullException>(() => limiter.WaitForSlotAsync());
    }

    [Fact]
    public async Task ReportRateLimited_ForcesNextWaitToRespectRetryAfter()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(), clock);

        limiter.ReportRateLimited(TimeSpan.FromSeconds(3));

        var task = limiter.WaitForSlotAsync();
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromSeconds(2));
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromSeconds(2));
        await task;
    }

    [Fact]
    public async Task ReportRateLimited_ResetsAppWindowsToo_NotJustTheMethodBucket()
    {
        // Riot's X-Rate-Limit-Type distinguishes app/method/service, but RiotApiResult.RateLimited
        // doesn't carry that distinction — ReportRateLimited must treat every window as
        // potentially exhausted rather than assuming it was always the method bucket.
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(matchCapacity: 100000, matchRefillPerSecond: 100000), clock);

        limiter.ReportRateLimited(TimeSpan.FromSeconds(3));

        var task = limiter.WaitForSlotAsync();
        Assert.False(task.IsCompleted); // would already be true if only the (generous) match bucket mattered

        // Slightly more than 3s: the reset pushes the wait to 3s plus a small accrual epsilon
        // (time to earn the 1 token after refill resumes), not exactly 3s flat.
        clock.Advance(TimeSpan.FromSeconds(4));
        await task;
    }

    [Fact]
    public async Task WaitForSlotAsync_RiotPersonalKeyDefaults_AllowsBurstOfTwentyThenThrottlesToShortWindowRate()
    {
        // Regression check for the dual-window fix: with the real Riot personal-key defaults
        // (20/1s + 100/120s), an initial burst of 20 must be admitted immediately (matching the
        // documented short-window burst allowance) rather than throttled down to the long
        // window's much slower ~0.833/s rate from the very first request.
        var clock = new FakeClock();
        var options = new RateLimiterOptions { MatchBucketCapacity = 100000, MatchBucketRefillPerSecond = 100000 };
        var limiter = new TokenBucketLimiter(options, clock); // AppShort/AppLong left at their real Riot-personal-key defaults; match bucket generous to isolate the app windows

        var tasks = Enumerable.Range(0, 20).Select(_ => limiter.WaitForSlotAsync()).ToList();
        await Task.Yield();

        Assert.All(tasks, t => Assert.True(t.IsCompleted));
    }
}
