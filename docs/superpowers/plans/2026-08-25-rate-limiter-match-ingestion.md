# Rate Limiter & Match/Timeline Ingestion (Phase 6 / REQ-DATA-002, REQ-DATA-003) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A dual-bucket token-bucket rate limiter (testable via an injectable clock, no real delays in tests) gating every Match-V5/Timeline call, and a `MatchIngestionJob` that fetches a linked account's recent ranked matches + timelines through it, persisting raw JSON immutably and idempotently, wired into `Clarity.Worker` via Hangfire-on-Postgres for both a recurring and an on-demand trigger.

**Architecture:** `TokenBucketLimiter` holds two lazily-refilled buckets (app-wide, Match-V5-method) computed on demand from an injected `IClock` (no background timer — refill amount is `elapsed-time × rate`, computed at each acquisition attempt under an async lock) so a `FakeClock` can drive tests deterministically without `Task.Delay`. `MatchIngestionJob` orchestrates: fetch match-ID list → diff against `matches.riot_match_id` (query-first) → for each new ID, fetch match (skip+continue on 404, retry-after-backoff on 429) → skip timeline fetch entirely for non-ranked queues (partial cost savings) → fetch timeline → insert one fully-assembled `Match` row (core fields + both raw JSON blobs) in one `SaveChangesAsync` call, so a crash mid-batch leaves only fully-formed rows. `Clarity.Worker` adds Hangfire (Postgres storage, its own auto-managed schema) and a `RecurringIngestionScheduler` that Hangfire calls on a configurable cron (default hourly) to sweep every linked account, plus a plain on-demand method Phase 14 will later call from an API endpoint.

**Tech Stack:** Hangfire.Core / Hangfire.AspNetCore (DI registration only — no dashboard UI, `Clarity.Worker` is a plain generic host, not a web host) / Hangfire.PostgreSql, EF Core 9 (existing), xUnit (existing).

## Global Constraints

- Touch only `src/Clarity.Ingestion/{RateLimiting,MatchIngestion}/`, `src/Clarity.Worker/`, `src/Clarity.Persistence` (match repository only — `AccountRepository.cs` stays untouched this phase), and their test projects.
- No message queue (Kafka/RabbitMQ) — Hangfire-on-Postgres only, per Spec Technology Decisions.
- Do not implement Game State Reconstruction, Participant/Timeline/GameEvent/GameState row population, or any analysis logic — this phase stops at raw match+timeline JSON correctly and idempotently persisted on the `matches` row. That population is Phase 7.
- Do not implement the `POST /api/v1/accounts/{id}/ingest` API endpoint — only the Worker-side method it will call (Phase 14 wires the endpoint).
- **Known, disclosed compromise (file-scope forced, not an oversight):** "raw JSON" stored is our own Phase 4 typed DTOs re-serialized via `RiotApiJsonOptions.Default`, not Riot's literal original response bytes. `IRiotApiClient` (Phase 4, `src/Clarity.Ingestion/RiotApi/`) doesn't expose the raw response body anywhere, and extending it to do so is out of this phase's file scope. `ChallengesDto`'s `[JsonExtensionData]` means unknown challenge fields survive the round-trip; fields on other nested DTOs without extension-data (e.g. `ParticipantDto`, event DTOs) would not, if Riot ever sends something Phase 4 doesn't model. Flag as an open question in the final summary.
- **Known, disclosed compromise (same reason):** `IRiotApiClient.GetMatchIdsByPuuidAsync` has no `queue` filter parameter (Phase 4 didn't add one), so ranked-only filtering happens client-side after fetching each match's full detail (to learn its `queueId`) — the match-detail fetch cost is unavoidable per candidate ID, but the more expensive timeline fetch is correctly skipped for non-ranked matches. True server-side filtering would need a Phase 4 `IRiotApiClient` change. Flag as an open question.
- Package versions: resolve via `dotnet add package` (contacts NuGet, picks current stable) rather than hand-typing version numbers, consistent with how new dependencies were vetted in Phases 4–5.

## File Structure

```
src/Clarity.Ingestion/RateLimiting/
  IClock.cs                          (IClock + SystemClock)
  RateLimiterOptions.cs
  RateLimiterExceptions.cs           (RateLimiterQueueFullException)
  ITokenBucketLimiter.cs
  TokenBucketLimiter.cs
  ServiceCollectionExtensions.cs     (AddTokenBucketLimiter)

src/Clarity.Ingestion/MatchIngestion/
  MatchIngestionOptions.cs
  MatchIngestionResult.cs
  MatchIngestionException.cs
  IMatchIngestionJob.cs
  MatchIngestionJob.cs
  ServiceCollectionExtensions.cs     (AddMatchIngestion)

src/Clarity.Persistence/Repositories/MatchRepository.cs   (modify — insert-only raw-JSON AddAsync, GetExistingRiotMatchIdsAsync)

src/Clarity.Worker/
  Jobs/RecurringIngestionScheduler.cs
  Program.cs                        (modify — DI wiring, Hangfire, recurring job registration)
  appsettings.json                  (modify — RiotApi/RateLimiter/Ingestion config)
  Worker.cs                          (delete — superseded by Hangfire's own BackgroundJobServer)
  Clarity.Worker.csproj             (modify — Hangfire packages)

tests/Clarity.Ingestion.Tests/RateLimiting/
  FakeClock.cs
  TokenBucketLimiterTests.cs

tests/Clarity.Ingestion.Tests/MatchIngestion/
  FakeMatchRepository.cs
  NoOpTokenBucketLimiter.cs
  MatchIngestionJobTests.cs

tests/Clarity.Api.IntegrationTests/Repositories/MatchRepositoryTests.cs   (modify — update call sites for new AddAsync signature)
tests/Clarity.Api.IntegrationTests/MatchIngestion/MatchIngestionJobIntegrationTests.cs
```

---

## Task 1: TokenBucketLimiter + injectable clock

**Files:** all of `src/Clarity.Ingestion/RateLimiting/*.cs` above, plus `tests/Clarity.Ingestion.Tests/RateLimiting/{FakeClock,TokenBucketLimiterTests}.cs`.

**Interfaces:**
- Produces: `IClock { DateTimeOffset UtcNow; Task Delay(TimeSpan, CancellationToken); }`, `ITokenBucketLimiter { Task WaitForSlotAsync(CancellationToken); void ReportRateLimited(TimeSpan? retryAfter); }`, `RateLimiterOptions` — consumed by `MatchIngestionJob` (Task 2) and `Program.cs` (Task 4).

- [ ] **Step 1: Write `IClock.cs`**

```csharp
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
```

- [ ] **Step 2: Write `RateLimiterOptions.cs`**

```csharp
namespace Clarity.Ingestion.RateLimiting;

/// <summary>
/// Defaults approximate Riot's documented personal-key limits (Spec §8.3: "roughly 20
/// requests/second and 100 requests/2 minutes") collapsed into one bucket per constraint pair —
/// a single (capacity, refill-rate) token bucket can't represent two simultaneous windows
/// exactly, so capacity is pinned to the tighter burst figure (20) and refill to the tighter
/// sustained figure (100/120s) as the conservative choice. The Match-V5 method bucket has no
/// Spec-given number; its defaults here are a placeholder, not verified against live Riot
/// documentation — see the Phase 6 completion summary's open question.
/// </summary>
public sealed class RateLimiterOptions
{
    public double AppBucketCapacity { get; set; } = 20;
    public double AppBucketRefillPerSecond { get; set; } = 100.0 / 120.0;

    public double MatchBucketCapacity { get; set; } = 100;
    public double MatchBucketRefillPerSecond { get; set; } = 100.0 / 60.0;

    /// <summary>Used when Riot returns 429 without a Retry-After header.</summary>
    public TimeSpan DefaultRetryAfter { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Callers beyond this queue depth fail fast with <see cref="RateLimiterQueueFullException"/> instead of growing the wait queue unboundedly.</summary>
    public int MaxQueueDepth { get; set; } = 200;
}
```

- [ ] **Step 3: Write `RateLimiterExceptions.cs`**

```csharp
namespace Clarity.Ingestion.RateLimiting;

public sealed class RateLimiterQueueFullException(int maxQueueDepth)
    : Exception($"Rate limiter queue depth exceeded the configured maximum of {maxQueueDepth}.");
```

- [ ] **Step 4: Write `ITokenBucketLimiter.cs`**

```csharp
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
```

- [ ] **Step 5: Write `TokenBucketLimiter.cs`**

```csharp
namespace Clarity.Ingestion.RateLimiting;

public sealed class TokenBucketLimiter : ITokenBucketLimiter
{
    private readonly RateLimiterOptions _options;
    private readonly IClock _clock;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private int _waiting;

    private double _appTokens;
    private DateTimeOffset _appLastRefill;
    private double _matchTokens;
    private DateTimeOffset _matchLastRefill;

    public TokenBucketLimiter(RateLimiterOptions options, IClock clock)
    {
        _options = options;
        _clock = clock;
        _appTokens = options.AppBucketCapacity;
        _matchTokens = options.MatchBucketCapacity;
        _appLastRefill = clock.UtcNow;
        _matchLastRefill = clock.UtcNow;
    }

    public async Task WaitForSlotAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Increment(ref _waiting) > _options.MaxQueueDepth)
        {
            Interlocked.Decrement(ref _waiting);
            throw new RateLimiterQueueFullException(_options.MaxQueueDepth);
        }

        try
        {
            while (true)
            {
                TimeSpan waitTime;
                await _gate.WaitAsync(cancellationToken);
                try
                {
                    RefillApp();
                    RefillMatch();

                    if (_appTokens >= 1.0 && _matchTokens >= 1.0)
                    {
                        _appTokens -= 1.0;
                        _matchTokens -= 1.0;
                        return;
                    }

                    var appWait = _appTokens >= 1.0
                        ? TimeSpan.Zero
                        : TimeSpan.FromSeconds((1.0 - _appTokens) / _options.AppBucketRefillPerSecond);
                    var matchWait = _matchTokens >= 1.0
                        ? TimeSpan.Zero
                        : TimeSpan.FromSeconds((1.0 - _matchTokens) / _options.MatchBucketRefillPerSecond);
                    waitTime = appWait > matchWait ? appWait : matchWait;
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
        var delay = retryAfter ?? _options.DefaultRetryAfter;

        _gate.Wait();
        try
        {
            var resumeAt = _clock.UtcNow + delay;
            _matchTokens = 0;
            _matchLastRefill = resumeAt;
        }
        finally
        {
            _gate.Release();
        }
    }

    private void RefillApp()
    {
        var now = _clock.UtcNow;
        var elapsedSeconds = (now - _appLastRefill).TotalSeconds;
        if (elapsedSeconds > 0)
        {
            _appTokens = Math.Min(_options.AppBucketCapacity, _appTokens + (elapsedSeconds * _options.AppBucketRefillPerSecond));
            _appLastRefill = now;
        }
    }

    private void RefillMatch()
    {
        var now = _clock.UtcNow;
        var elapsedSeconds = (now - _matchLastRefill).TotalSeconds;
        if (elapsedSeconds > 0)
        {
            _matchTokens = Math.Min(_options.MatchBucketCapacity, _matchTokens + (elapsedSeconds * _options.MatchBucketRefillPerSecond));
            _matchLastRefill = now;
        }
    }
}
```

Note: `ReportRateLimited` uses `_gate.Wait()` (sync) rather than `WaitAsync` — it's called from inside `MatchIngestionJob`'s retry loop, never itself awaited concurrently with a `WaitForSlotAsync` holding the gate for long, and keeping it synchronous keeps the method simple (no async needed on the interface for a state-correction call). Contention here is negligible (a single quick field-assignment section).

- [ ] **Step 6: Write `ServiceCollectionExtensions.cs`**

```csharp
using Microsoft.Extensions.DependencyInjection;

namespace Clarity.Ingestion.RateLimiting;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTokenBucketLimiter(
        this IServiceCollection services, Action<RateLimiterOptions>? configure = null)
    {
        var options = new RateLimiterOptions();
        configure?.Invoke(options);
        services.AddSingleton(options);
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ITokenBucketLimiter, TokenBucketLimiter>();
        return services;
    }
}
```

- [ ] **Step 7: Write `tests/Clarity.Ingestion.Tests/RateLimiting/FakeClock.cs`**

```csharp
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
```

- [ ] **Step 8: Write `TokenBucketLimiterTests.cs`**

```csharp
using Clarity.Ingestion.RateLimiting;

namespace Clarity.Ingestion.Tests.RateLimiting;

public sealed class TokenBucketLimiterTests
{
    private static RateLimiterOptions Options(
        double appCapacity = 5, double appRefillPerSecond = 1,
        double matchCapacity = 5, double matchRefillPerSecond = 1, int maxQueueDepth = 10) => new()
    {
        AppBucketCapacity = appCapacity,
        AppBucketRefillPerSecond = appRefillPerSecond,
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
    public async Task WaitForSlotAsync_BucketExhausted_WaitsExactlyUntilRefill()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(appCapacity: 1, appRefillPerSecond: 1, matchCapacity: 10, matchRefillPerSecond: 10), clock);
        await limiter.WaitForSlotAsync(); // drains the app bucket's single token

        var task = limiter.WaitForSlotAsync();
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromMilliseconds(999));
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromMilliseconds(2));
        await task; // refilled at exactly 1s for a 1 token/sec app bucket
    }

    [Fact]
    public async Task WaitForSlotAsync_MethodBucketExhaustedButAppBucketHasRoom_StillBlocks()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(appCapacity: 100, appRefillPerSecond: 100, matchCapacity: 1, matchRefillPerSecond: 1), clock);
        await limiter.WaitForSlotAsync(); // drains the match bucket's single token; app bucket still has ~99

        var task = limiter.WaitForSlotAsync();
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromSeconds(1));
        await task;
    }

    [Fact]
    public async Task WaitForSlotAsync_AppBucketExhaustedButMethodBucketHasRoom_StillBlocks()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(appCapacity: 1, appRefillPerSecond: 1, matchCapacity: 100, matchRefillPerSecond: 100), clock);
        await limiter.WaitForSlotAsync(); // drains the app bucket's single token; match bucket still has ~99

        var task = limiter.WaitForSlotAsync();
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromSeconds(1));
        await task;
    }

    [Fact]
    public async Task WaitForSlotAsync_ManyConcurrentRequests_AllCompleteAsTokensRefill()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(appCapacity: 2, appRefillPerSecond: 1, matchCapacity: 100, matchRefillPerSecond: 100), clock);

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
        var limiter = new TokenBucketLimiter(Options(appCapacity: 0, appRefillPerSecond: 0.0001, maxQueueDepth: 2), clock);

        var t1 = limiter.WaitForSlotAsync();
        var t2 = limiter.WaitForSlotAsync();

        await Assert.ThrowsAsync<RateLimiterQueueFullException>(() => limiter.WaitForSlotAsync());
    }

    [Fact]
    public async Task ReportRateLimited_ForcesNextWaitToRespectRetryAfter()
    {
        var clock = new FakeClock();
        var limiter = new TokenBucketLimiter(Options(matchCapacity: 100, matchRefillPerSecond: 100), clock);

        limiter.ReportRateLimited(TimeSpan.FromSeconds(3));

        var task = limiter.WaitForSlotAsync();
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromSeconds(2));
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromSeconds(2));
        await task;
    }
}
```

- [ ] **Step 9: Build and run**

Run: `dotnet build src/Clarity.Ingestion/Clarity.Ingestion.csproj` then `dotnet test tests/Clarity.Ingestion.Tests/Clarity.Ingestion.Tests.csproj`
Expected: builds clean; all `TokenBucketLimiterTests` pass alongside the existing 14.

- [ ] **Step 10: Commit**

```bash
git add src/Clarity.Ingestion/RateLimiting/ tests/Clarity.Ingestion.Tests/RateLimiting/
git commit -m "feat(ingestion): add dual-bucket TokenBucketLimiter with injectable clock"
```

---

## Task 2: MatchRepository changes (insert-only raw JSON)

**Files:**
- Modify: `src/Clarity.Persistence/Repositories/MatchRepository.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/Repositories/MatchRepositoryTests.cs` (existing Phase 2 call sites break — this is the file's own "corresponding test" so updating it is in scope)

**Interfaces:**
- Produces: `IMatchRepository.AddAsync(Match, string rawMatchJson, string rawTimelineJson, CancellationToken)` (replaces the old 2-arg signature — this IS the enforcement mechanism: no other method ever touches the raw JSON shadow columns), `IMatchRepository.GetExistingRiotMatchIdsAsync(IEnumerable<string>, CancellationToken)`.

- [ ] **Step 1: Rewrite `MatchRepository.cs`**

```csharp
using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IMatchRepository
{
    Task<Match?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Match?> GetByRiotMatchIdAsync(string riotMatchId, CancellationToken cancellationToken = default);
    Task<HashSet<string>> GetExistingRiotMatchIdsAsync(IEnumerable<string> riotMatchIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// The only way raw_match_json/raw_timeline_json are ever written — both are set exactly
    /// once, at insert time. There is deliberately no Update method for them (Spec §10.3: raw
    /// ingested facts are immutable once stored).
    /// </summary>
    Task AddAsync(Match match, string rawMatchJson, string rawTimelineJson, CancellationToken cancellationToken = default);
}

public sealed class MatchRepository(ClarityDbContext dbContext) : IMatchRepository
{
    public Task<Match?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Matches.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<Match?> GetByRiotMatchIdAsync(string riotMatchId, CancellationToken cancellationToken = default) =>
        dbContext.Matches.SingleOrDefaultAsync(m => m.RiotMatchId == riotMatchId, cancellationToken);

    public async Task<HashSet<string>> GetExistingRiotMatchIdsAsync(
        IEnumerable<string> riotMatchIds, CancellationToken cancellationToken = default)
    {
        var candidates = riotMatchIds.ToList();
        var existing = await dbContext.Matches
            .Where(m => candidates.Contains(m.RiotMatchId))
            .Select(m => m.RiotMatchId)
            .ToListAsync(cancellationToken);
        return [.. existing];
    }

    public async Task AddAsync(
        Match match, string rawMatchJson, string rawTimelineJson, CancellationToken cancellationToken = default)
    {
        await dbContext.Matches.AddAsync(match, cancellationToken);
        dbContext.Entry(match).Property("RawMatchJson").CurrentValue = rawMatchJson;
        dbContext.Entry(match).Property("RawTimelineJson").CurrentValue = rawTimelineJson;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
```

- [ ] **Step 2: Fix the existing Phase 2 test's call sites**

In `tests/Clarity.Api.IntegrationTests/Repositories/MatchRepositoryTests.cs`, every `repository.AddAsync(match)` call becomes `repository.AddAsync(match, "{}", "{}")` (the tests don't assert on raw JSON content — Task 6's new integration test covers that).

- [ ] **Step 3: Build**

Run: `dotnet build Clarity.sln`
Expected: succeeds (this touches a public interface — confirm no other caller exists yet; `MatchIngestionJob` from Task 3 is the only real production caller, written against the new signature from the start).

- [ ] **Step 4: Commit**

```bash
git add src/Clarity.Persistence/Repositories/MatchRepository.cs tests/Clarity.Api.IntegrationTests/Repositories/MatchRepositoryTests.cs
git commit -m "feat(persistence): make match repository raw-JSON insert-only, add batch existence check"
```

---

## Task 3: MatchIngestionJob

**Files:**
- Create: `src/Clarity.Ingestion/MatchIngestion/{MatchIngestionOptions,MatchIngestionResult,MatchIngestionException,IMatchIngestionJob,MatchIngestionJob,ServiceCollectionExtensions}.cs`

**Interfaces:**
- Consumes: `IRiotApiClient`, `RiotApiResult<T>`, `RiotApiJsonOptions` (Phase 4); `IAccountRepository` (Phase 5); `IMatchRepository` (Task 2); `ITokenBucketLimiter` (Task 1).
- Produces: `IMatchIngestionJob.IngestRecentMatchesAsync(Guid accountId, int count = 20, CancellationToken)` → `Task<MatchIngestionResult>` — consumed by `RecurringIngestionScheduler` (Task 4) and both test tiers (Task 5/6).

- [ ] **Step 1: Write the small supporting types**

`MatchIngestionOptions.cs`:
```csharp
namespace Clarity.Ingestion.MatchIngestion;

public sealed class MatchIngestionOptions
{
    /// <summary>Riot queue IDs treated as "ranked" (Spec's "ranked matches" framing). 420 = Ranked Solo/Duo, 440 = Ranked Flex.</summary>
    public IReadOnlySet<int> RankedQueueIds { get; set; } = new HashSet<int> { 420, 440 };
}
```

`MatchIngestionResult.cs`:
```csharp
namespace Clarity.Ingestion.MatchIngestion;

public sealed record MatchIngestionResult(
    int CandidateMatchIds, int NewMatchesIngested, int AlreadyIngested, int SkippedNonRanked, int SkippedNotFound);
```

`MatchIngestionException.cs`:
```csharp
namespace Clarity.Ingestion.MatchIngestion;

/// <summary>Riot returned a response Clarity's Phase 4 DTOs could not parse, for a call the batch cannot proceed without (the match-ID list itself). Individual match/timeline parse failures are logged and skipped instead — see MatchIngestionJob.</summary>
public sealed class MatchIngestionException(string message) : Exception(message);
```

`IMatchIngestionJob.cs`:
```csharp
namespace Clarity.Ingestion.MatchIngestion;

public interface IMatchIngestionJob
{
    /// <summary>
    /// Fetches up to <paramref name="count"/> of the account's most recent match IDs, diffs
    /// against already-persisted riot_match_ids (never re-ingests), and for each new ranked
    /// match, fetches + persists its match and timeline JSON in one insert. Safe to re-run —
    /// idempotent — and safe to cancel mid-batch — every already-returned match is fully
    /// committed, nothing partial is ever left behind.
    /// </summary>
    Task<MatchIngestionResult> IngestRecentMatchesAsync(
        Guid accountId, int count = 20, CancellationToken cancellationToken = default);
}
```

- [ ] **Step 2: Write `MatchIngestionJob.cs`**

```csharp
using System.Text.Json;
using Clarity.Domain.Entities;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.RiotApi.Json;
using Clarity.Persistence.Repositories;
using Microsoft.Extensions.Logging;

namespace Clarity.Ingestion.MatchIngestion;

public sealed class MatchIngestionJob(
    IRiotApiClient riotApiClient,
    IAccountRepository accountRepository,
    IMatchRepository matchRepository,
    ITokenBucketLimiter rateLimiter,
    MatchIngestionOptions options,
    ILogger<MatchIngestionJob> logger) : IMatchIngestionJob
{
    public async Task<MatchIngestionResult> IngestRecentMatchesAsync(
        Guid accountId, int count = 20, CancellationToken cancellationToken = default)
    {
        var account = await accountRepository.GetByIdAsync(accountId, cancellationToken)
            ?? throw new MatchIngestionException($"No account found with id '{accountId}'.");

        var matchIdsResult = await CallWithRateLimitRetryAsync(
            ct => riotApiClient.GetMatchIdsByPuuidAsync(account.Puuid, count, 0, ct), cancellationToken);
        var candidateMatchIds = matchIdsResult switch
        {
            RiotApiResult<IReadOnlyList<string>>.Success success => success.Value,
            RiotApiResult<IReadOnlyList<string>>.NotFound => [],
            RiotApiResult<IReadOnlyList<string>>.ParseError parseError =>
                throw new MatchIngestionException(parseError.Message),
            _ => throw new MatchIngestionException("Unhandled match-ID-list result."),
        };

        var existingIds = await matchRepository.GetExistingRiotMatchIdsAsync(candidateMatchIds, cancellationToken);
        var newMatchIds = candidateMatchIds.Where(id => !existingIds.Contains(id)).ToList();

        var ingested = 0;
        var skippedNonRanked = 0;
        var skippedNotFound = 0;

        foreach (var matchId in newMatchIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var matchResult = await CallWithRateLimitRetryAsync(
                ct => riotApiClient.GetMatchByIdAsync(matchId, ct), cancellationToken);
            if (matchResult is RiotApiResult<Models.MatchDto>.NotFound)
            {
                logger.LogWarning("Match {MatchId} 404'd on fetch (likely a remade/cancelled game) — skipping.", matchId);
                skippedNotFound++;
                continue;
            }
            if (matchResult is RiotApiResult<Models.MatchDto>.ParseError matchParseError)
            {
                logger.LogWarning("Match {MatchId} failed to parse: {Message} — skipping.", matchId, matchParseError.Message);
                continue;
            }
            var matchDto = ((RiotApiResult<Models.MatchDto>.Success)matchResult).Value;

            if (!options.RankedQueueIds.Contains(matchDto.Info.QueueId))
            {
                skippedNonRanked++;
                continue;
            }

            var timelineResult = await CallWithRateLimitRetryAsync(
                ct => riotApiClient.GetMatchTimelineByIdAsync(matchId, ct), cancellationToken);
            if (timelineResult is RiotApiResult<Models.MatchTimelineDto>.NotFound)
            {
                logger.LogWarning("Match {MatchId} has no timeline available — skipping.", matchId);
                skippedNotFound++;
                continue;
            }
            if (timelineResult is RiotApiResult<Models.MatchTimelineDto>.ParseError timelineParseError)
            {
                logger.LogWarning("Timeline for {MatchId} failed to parse: {Message} — skipping.", matchId, timelineParseError.Message);
                continue;
            }
            var timelineDto = ((RiotApiResult<Models.MatchTimelineDto>.Success)timelineResult).Value;

            var match = new Match
            {
                Id = Guid.CreateVersion7(),
                RiotMatchId = matchId,
                GameVersion = matchDto.Info.GameVersion,
                QueueId = matchDto.Info.QueueId,
                GameStartUtc = DateTimeOffset.FromUnixTimeMilliseconds(matchDto.Info.GameStartTimestamp),
                DurationSeconds = ResolveDurationSeconds(matchDto.Info),
            };

            var rawMatchJson = JsonSerializer.Serialize(matchDto, RiotApiJsonOptions.Default);
            var rawTimelineJson = JsonSerializer.Serialize(timelineDto, RiotApiJsonOptions.Default);

            await matchRepository.AddAsync(match, rawMatchJson, rawTimelineJson, cancellationToken);
            ingested++;
        }

        return new MatchIngestionResult(candidateMatchIds.Count, ingested, existingIds.Count, skippedNonRanked, skippedNotFound);
    }

    /// <summary>Post-11.20 patches report GameDuration in seconds when GameEndTimestamp is present; earlier patches report milliseconds (Phase 4's MatchInfoDto doc comment).</summary>
    private static int ResolveDurationSeconds(Models.MatchInfoDto info) =>
        info.GameEndTimestamp.HasValue ? (int)info.GameDuration : (int)(info.GameDuration / 1000);

    private async Task<RiotApiResult<T>> CallWithRateLimitRetryAsync<T>(
        Func<CancellationToken, Task<RiotApiResult<T>>> call, CancellationToken cancellationToken)
    {
        while (true)
        {
            await rateLimiter.WaitForSlotAsync(cancellationToken);
            var result = await call(cancellationToken);
            if (result is RiotApiResult<T>.RateLimited rateLimited)
            {
                logger.LogInformation("Rate limited by Riot; backing off {RetryAfter} before retrying.", rateLimited.RetryAfter);
                rateLimiter.ReportRateLimited(rateLimited.RetryAfter);
                continue;
            }
            return result;
        }
    }
}
```

- [ ] **Step 3: Write `ServiceCollectionExtensions.cs`**

```csharp
using Microsoft.Extensions.DependencyInjection;

namespace Clarity.Ingestion.MatchIngestion;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMatchIngestion(
        this IServiceCollection services, Action<MatchIngestionOptions>? configure = null)
    {
        var options = new MatchIngestionOptions();
        configure?.Invoke(options);
        services.AddSingleton(options);
        services.AddScoped<IMatchIngestionJob, MatchIngestionJob>();
        return services;
    }
}
```

- [ ] **Step 4: Build**

Run: `dotnet build src/Clarity.Ingestion/Clarity.Ingestion.csproj`
Expected: succeeds.

- [ ] **Step 5: Commit**

```bash
git add src/Clarity.Ingestion/MatchIngestion/
git commit -m "feat(ingestion): add MatchIngestionJob (REQ-DATA-002)"
```

---

## Task 4: Clarity.Worker — Hangfire + RecurringIngestionScheduler

**Files:**
- Modify: `src/Clarity.Worker/Clarity.Worker.csproj` (Hangfire packages)
- Delete: `src/Clarity.Worker/Worker.cs`
- Create: `src/Clarity.Worker/Jobs/RecurringIngestionScheduler.cs`
- Modify: `src/Clarity.Worker/Program.cs`, `appsettings.json`

- [ ] **Step 1: Add Hangfire packages**

Run:
```bash
dotnet add src/Clarity.Worker/Clarity.Worker.csproj package Hangfire.Core
dotnet add src/Clarity.Worker/Clarity.Worker.csproj package Hangfire.AspNetCore
dotnet add src/Clarity.Worker/Clarity.Worker.csproj package Hangfire.PostgreSql
```
`Hangfire.AspNetCore` is added for its `IServiceCollection.AddHangfireServer()` DI extension — used without a Kestrel pipeline; `UseHangfireDashboard()` (needs `IApplicationBuilder`) is deliberately not called, since `Clarity.Worker` is a plain generic host, not a web host. No dashboard UI this phase — confirm via worker logs instead (see Task 7).

- [ ] **Step 2: Delete the Phase 0 skeleton `Worker.cs`**

Run: `git rm src/Clarity.Worker/Worker.cs`

Superseded by Hangfire's own `BackgroundJobServer` (registered via `AddHangfireServer()`), which is the real recurring-job processing loop from this phase onward — the old 1-second "Worker running at: {time}" log loop has nothing left to do.

- [ ] **Step 3: Write `Jobs/RecurringIngestionScheduler.cs`**

```csharp
using Clarity.Ingestion.MatchIngestion;
using Clarity.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clarity.Worker.Jobs;

/// <summary>
/// Hangfire calls <see cref="RunForAllLinkedAccountsAsync"/> on the configured recurring
/// schedule. <see cref="TriggerIngestionForAccountAsync"/> is the on-demand entry point Phase 14
/// will call from POST /api/v1/accounts/{id}/ingest — not wired to any endpoint yet, exists so
/// there's something to call.
/// </summary>
public sealed class RecurringIngestionScheduler(
    ClarityDbContext dbContext, IMatchIngestionJob matchIngestionJob, ILogger<RecurringIngestionScheduler> logger)
{
    public async Task RunForAllLinkedAccountsAsync(CancellationToken cancellationToken = default)
    {
        // IAccountRepository has no "get all" method, and Phase 6's constraints keep
        // AccountRepository.cs untouched this phase (Persistence changes are match-repository-
        // only) — querying the DbSet directly here is the pragmatic, non-invasive alternative.
        var accountIds = await dbContext.Accounts.Select(a => a.Id).ToListAsync(cancellationToken);

        foreach (var accountId in accountIds)
        {
            await TriggerIngestionForAccountAsync(accountId, cancellationToken: cancellationToken);
        }
    }

    public async Task TriggerIngestionForAccountAsync(
        Guid accountId, int count = 20, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await matchIngestionJob.IngestRecentMatchesAsync(accountId, count, cancellationToken);
            logger.LogInformation(
                "Ingestion for account {AccountId}: {New} new, {AlreadyIngested} already known, " +
                "{SkippedNonRanked} non-ranked skipped, {SkippedNotFound} not-found skipped (of {Candidates} candidates).",
                accountId, result.NewMatchesIngested, result.AlreadyIngested,
                result.SkippedNonRanked, result.SkippedNotFound, result.CandidateMatchIds);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ingestion failed for account {AccountId}.", accountId);
        }
    }
}
```

- [ ] **Step 4: Rewrite `Program.cs`**

```csharp
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Jobs;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

builder.Services.AddDbContext<ClarityDbContext>(options =>
    ((DbContextOptionsBuilder<ClarityDbContext>)options).UseClarityDefaults(connectionString));

builder.Services.AddRiotApiClient(options =>
{
    options.ApiKey = builder.Configuration["RIOT_API_KEY"]
        ?? throw new InvalidOperationException("RIOT_API_KEY is not configured.");
    options.PlatformRegion = builder.Configuration["RiotApi:PlatformRegion"] ?? "euw1";
    options.ContinentalRegion = builder.Configuration["RiotApi:ContinentalRegion"] ?? "europe";
});

builder.Services.AddTokenBucketLimiter(options =>
{
    options.AppBucketCapacity = builder.Configuration.GetValue("RateLimiter:AppBucketCapacity", options.AppBucketCapacity);
    options.AppBucketRefillPerSecond = builder.Configuration.GetValue("RateLimiter:AppBucketRefillPerSecond", options.AppBucketRefillPerSecond);
    options.MatchBucketCapacity = builder.Configuration.GetValue("RateLimiter:MatchBucketCapacity", options.MatchBucketCapacity);
    options.MatchBucketRefillPerSecond = builder.Configuration.GetValue("RateLimiter:MatchBucketRefillPerSecond", options.MatchBucketRefillPerSecond);
    options.MaxQueueDepth = builder.Configuration.GetValue("RateLimiter:MaxQueueDepth", options.MaxQueueDepth);
});

builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<IMatchRepository, MatchRepository>();
builder.Services.AddMatchIngestion();
builder.Services.AddScoped<RecurringIngestionScheduler>();

builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UsePostgreSqlStorage(c => c.UseNpgsqlConnection(connectionString)));
builder.Services.AddHangfireServer();

var host = builder.Build();

var ingestionCron = host.Services.GetRequiredService<IConfiguration>()["Ingestion:CronExpression"] ?? Cron.Hourly();
RecurringJob.AddOrUpdate<RecurringIngestionScheduler>(
    "recurring-match-ingestion",
    scheduler => scheduler.RunForAllLinkedAccountsAsync(CancellationToken.None),
    ingestionCron);

host.Run();
```

- [ ] **Step 5: Update `appsettings.json`**

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.Hosting.Lifetime": "Information"
    }
  },
  "RiotApi": {
    "PlatformRegion": "euw1",
    "ContinentalRegion": "europe"
  },
  "Ingestion": {
    "CronExpression": "0 * * * *"
  }
}
```

(`"0 * * * *"` is hourly — same as `Cron.Hourly()`, spelled out so it's visible/tunable from config without touching code, per the phase's "make the interval configurable... default hourly" requirement.)

- [ ] **Step 6: Build**

Run: `dotnet build Clarity.sln`
Expected: succeeds.

- [ ] **Step 7: Commit**

```bash
git add src/Clarity.Worker/
git commit -m "feat(worker): wire Hangfire-on-Postgres and RecurringIngestionScheduler"
```

---

## Task 5: Unit/contract tests for MatchIngestionJob

**Files:**
- Create: `tests/Clarity.Ingestion.Tests/MatchIngestion/{FakeMatchRepository,NoOpTokenBucketLimiter,MatchIngestionJobTests}.cs`

- [ ] **Step 1: Write `FakeMatchRepository.cs`**

```csharp
using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;

namespace Clarity.Ingestion.Tests.MatchIngestion;

internal sealed class FakeMatchRepository : IMatchRepository
{
    public List<(Match Match, string RawMatchJson, string RawTimelineJson)> AddedMatches { get; } = [];

    public Task<Match?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(AddedMatches.Select(a => a.Match).SingleOrDefault(m => m.Id == id));

    public Task<Match?> GetByRiotMatchIdAsync(string riotMatchId, CancellationToken cancellationToken = default) =>
        Task.FromResult(AddedMatches.Select(a => a.Match).SingleOrDefault(m => m.RiotMatchId == riotMatchId));

    public Task<HashSet<string>> GetExistingRiotMatchIdsAsync(
        IEnumerable<string> riotMatchIds, CancellationToken cancellationToken = default)
    {
        var existingIds = AddedMatches.Select(a => a.Match.RiotMatchId).ToHashSet();
        return Task.FromResult(riotMatchIds.Where(existingIds.Contains).ToHashSet());
    }

    public Task AddAsync(
        Match match, string rawMatchJson, string rawTimelineJson, CancellationToken cancellationToken = default)
    {
        AddedMatches.Add((match, rawMatchJson, rawTimelineJson));
        return Task.CompletedTask;
    }
}
```

- [ ] **Step 2: Write `NoOpTokenBucketLimiter.cs`**

```csharp
using Clarity.Ingestion.RateLimiting;

namespace Clarity.Ingestion.Tests.MatchIngestion;

/// <summary>Always-available limiter — isolates MatchIngestionJob's own logic from TokenBucketLimiter's timing behavior, which has its own dedicated unit tests.</summary>
internal sealed class NoOpTokenBucketLimiter : ITokenBucketLimiter
{
    public int ReportRateLimitedCallCount { get; private set; }

    public Task WaitForSlotAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public void ReportRateLimited(TimeSpan? retryAfter) => ReportRateLimitedCallCount++;
}
```

- [ ] **Step 3: Write `MatchIngestionJobTests.cs`**

Reuses `Clarity.Ingestion.Tests.Fakes.{FixtureHttpMessageHandler,SingleClientHttpClientFactory}` and `Fixtures/{match_full.json,timeline_full.json}` already in this project from Phase 4, plus `Clarity.Ingestion.Tests.AccountLinking.FakeAccountRepository` from Phase 5 (same assembly — all directly reusable, `internal` visibility is fine within one project).

```csharp
using System.Net;
using System.Net.Http.Headers;
using Clarity.Domain.Entities;
using Clarity.Ingestion.AccountLinking.Tests; // placeholder — see note below
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.Tests.AccountLinking;
using Clarity.Ingestion.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Clarity.Ingestion.Tests.MatchIngestion;

public sealed class MatchIngestionJobTests
{
    private const string Puuid = "match-ingestion-test-puuid";

    private static string LoadFixture(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private static MatchIngestionJob BuildJob(
        Func<HttpRequestMessage, HttpResponseMessage> responder, FakeMatchRepository matchRepository, Guid accountId)
    {
        var httpClient = new HttpClient(new FixtureHttpMessageHandler(responder));
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(httpClient),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));

        var accountRepository = new FakeAccountRepository();
        accountRepository.Seed(new Account
        {
            Id = accountId, PlayerId = Guid.CreateVersion7(), Puuid = Puuid,
            RiotGameName = "Faded Sky", RiotTagLine = "EUW", Region = "euw1",
            LinkedAtUtc = DateTimeOffset.UtcNow, SummonerLevel = 100,
        });

        return new MatchIngestionJob(
            riotClient, accountRepository, matchRepository, new NoOpTokenBucketLimiter(),
            new MatchIngestionOptions(), NullLogger<MatchIngestionJob>.Instance);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_TwoNewMatches_IngestsBoth()
    {
        var matchIds = new[] { "NA1_1000000001", "NA1_1000000002" };
        var responder = FixedResponder(matchIds);
        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(responder, matchRepository, accountId);

        var result = await job.IngestRecentMatchesAsync(accountId, count: 2);

        Assert.Equal(2, result.NewMatchesIngested);
        Assert.Equal(2, matchRepository.AddedMatches.Count);
        Assert.Contains(matchRepository.AddedMatches, a => a.Match.RiotMatchId == matchIds[0]);
        Assert.Contains(matchRepository.AddedMatches, a => a.Match.RiotMatchId == matchIds[1]);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_AlreadyIngestedMatch_IsSkipped()
    {
        var matchIds = new[] { "NA1_2000000001" };
        var responder = FixedResponder(matchIds);
        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(responder, matchRepository, accountId);

        await job.IngestRecentMatchesAsync(accountId, count: 1);
        var second = await job.IngestRecentMatchesAsync(accountId, count: 1);

        Assert.Equal(0, second.NewMatchesIngested);
        Assert.Equal(1, second.AlreadyIngested);
        Assert.Single(matchRepository.AddedMatches);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_RateLimitedOnSecondMatch_RetriesAndIngestsBoth()
    {
        var matchIds = new[] { "NA1_3000000001", "NA1_3000000002" };
        var attemptedSecondMatch = false;

        HttpResponseMessage Responder(HttpRequestMessage request)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/ids"))
            {
                return JsonResponse(HttpStatusCode.OK, System.Text.Json.JsonSerializer.Serialize(matchIds));
            }
            if (path.EndsWith(matchIds[1]) && !path.EndsWith("timeline") && !attemptedSecondMatch)
            {
                attemptedSecondMatch = true;
                var response = JsonResponse((HttpStatusCode)429, "{}");
                response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
                return response;
            }
            if (path.EndsWith("timeline"))
            {
                return JsonResponse(HttpStatusCode.OK, LoadFixture("timeline_full.json"));
            }
            return JsonResponse(HttpStatusCode.OK, LoadFixture("match_full.json"));
        }

        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(Responder, matchRepository, accountId);

        var result = await job.IngestRecentMatchesAsync(accountId, count: 2);

        Assert.Equal(2, result.NewMatchesIngested);
        Assert.Contains(matchRepository.AddedMatches, a => a.Match.RiotMatchId == matchIds[1]);
        Assert.True(attemptedSecondMatch);
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_MatchNotFound_SkipsAndContinuesBatch()
    {
        var matchIds = new[] { "NA1_4000000001", "NA1_4000000002" };

        HttpResponseMessage Responder(HttpRequestMessage request)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/ids"))
            {
                return JsonResponse(HttpStatusCode.OK, System.Text.Json.JsonSerializer.Serialize(matchIds));
            }
            if (path.EndsWith(matchIds[0]) && !path.EndsWith("timeline"))
            {
                return JsonResponse(HttpStatusCode.NotFound, "{}"); // remade/cancelled game
            }
            if (path.EndsWith("timeline"))
            {
                return JsonResponse(HttpStatusCode.OK, LoadFixture("timeline_full.json"));
            }
            return JsonResponse(HttpStatusCode.OK, LoadFixture("match_full.json"));
        }

        var matchRepository = new FakeMatchRepository();
        var accountId = Guid.CreateVersion7();
        var job = BuildJob(Responder, matchRepository, accountId);

        var result = await job.IngestRecentMatchesAsync(accountId, count: 2);

        Assert.Equal(1, result.NewMatchesIngested);
        Assert.Equal(1, result.SkippedNotFound);
        Assert.Contains(matchRepository.AddedMatches, a => a.Match.RiotMatchId == matchIds[1]);
    }

    private static Func<HttpRequestMessage, HttpResponseMessage> FixedResponder(IReadOnlyList<string> matchIds) => request =>
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/ids"))
        {
            return JsonResponse(HttpStatusCode.OK, System.Text.Json.JsonSerializer.Serialize(matchIds));
        }
        if (path.EndsWith("timeline"))
        {
            return JsonResponse(HttpStatusCode.OK, LoadFixture("timeline_full.json"));
        }
        return JsonResponse(HttpStatusCode.OK, LoadFixture("match_full.json"));
    };
}
```

Drop the stray `using Clarity.Ingestion.AccountLinking.Tests;` line above before saving — leftover from drafting, not a real namespace; the actual dependency is `using Clarity.Ingestion.Tests.AccountLinking;` for `FakeAccountRepository`, already listed.

- [ ] **Step 4: Run**

Run: `dotnet test tests/Clarity.Ingestion.Tests/Clarity.Ingestion.Tests.csproj`
Expected: all pass (14 existing + 6 `TokenBucketLimiterTests` + 4 `MatchIngestionJobTests` = 24).

- [ ] **Step 5: Commit**

```bash
git add tests/Clarity.Ingestion.Tests/MatchIngestion/
git commit -m "test(ingestion): unit/contract tests for MatchIngestionJob including 429 mid-batch retry"
```

---

## Task 6: Integration tests (Testcontainers Postgres)

**Files:**
- Create: `tests/Clarity.Api.IntegrationTests/MatchIngestion/MatchIngestionJobIntegrationTests.cs`

Reuses `PostgresFixture`/`PostgresCollection` (Phase 2) and `Clarity.Api.IntegrationTests.Fakes.{FixtureHttpMessageHandler,SingleClientHttpClientFactory}` (Phase 5) already in this project.

- [ ] **Step 1: First, make the local `FixtureHttpMessageHandler` respect cancellation**

Edit `tests/Clarity.Api.IntegrationTests/Fakes/FixtureHttpMessageHandler.cs`:

```csharp
namespace Clarity.Api.IntegrationTests.Fakes;

internal sealed class FixtureHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(responder(request));
    }
}
```

(This is what makes the mid-batch-cancellation test in Step 3 below actually work — without it, a cancelled token wouldn't be observed until the next explicit check inside `MatchIngestionJob`.)

- [ ] **Step 2: Write the idempotency test**

```csharp
using System.Net;
using System.Text.Json;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Domain.Entities;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RiotApi;
using Clarity.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Clarity.Api.IntegrationTests.MatchIngestion;

[Collection(PostgresCollection.Name)]
public sealed class MatchIngestionJobIntegrationTests(PostgresFixture fixture)
{
    private const string Puuid = "integration-ingestion-puuid";
    private static readonly string[] MatchIds = ["NA1_5000000001", "NA1_5000000002", "NA1_5000000003"];

    private async Task<Guid> SeedAccountAsync()
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Ingestion Test Player", CreatedAtUtc = DateTimeOffset.UtcNow };
        var account = new Account
        {
            Id = Guid.CreateVersion7(), PlayerId = player.Id, Puuid = Puuid,
            RiotGameName = "Faded Sky", RiotTagLine = "EUW", Region = "euw1",
            LinkedAtUtc = DateTimeOffset.UtcNow, SummonerLevel = 100,
        };
        dbContext.Players.Add(player);
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync();
        return account.Id;
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private static string BuildMatchJson(string matchId) => $$"""
        {
          "metadata": { "dataVersion": "2", "matchId": "{{matchId}}", "participants": [] },
          "info": {
            "gameCreation": 1732300800000, "gameDuration": 1800, "gameEndTimestamp": 1732302600000,
            "gameId": 1, "gameMode": "CLASSIC", "gameName": "test", "gameStartTimestamp": 1732300800000,
            "gameType": "MATCHED_GAME", "gameVersion": "14.23.1", "mapId": 11, "platformId": "NA1",
            "queueId": 420, "participants": [], "teams": []
          }
        }
        """;

    private static string BuildTimelineJson(string matchId) => $$"""
        {
          "metadata": { "dataVersion": "2", "matchId": "{{matchId}}", "participants": [] },
          "info": { "frameInterval": 60000, "gameId": 1, "participants": [], "frames": [] }
        }
        """;

    private static HttpResponseMessage StandardResponder(HttpRequestMessage request, Action<string>? onMatchDetailRequested = null)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/ids"))
        {
            return JsonResponse(HttpStatusCode.OK, JsonSerializer.Serialize(MatchIds));
        }
        if (path.EndsWith("/timeline"))
        {
            var matchId = MatchIds.Single(id => path.Contains(id));
            return JsonResponse(HttpStatusCode.OK, BuildTimelineJson(matchId));
        }
        var requestedMatchId = MatchIds.Single(id => path.EndsWith(id));
        onMatchDetailRequested?.Invoke(requestedMatchId);
        return JsonResponse(HttpStatusCode.OK, BuildMatchJson(requestedMatchId));
    }

    private static MatchIngestionJob BuildJob(
        Func<HttpRequestMessage, HttpResponseMessage> responder, Persistence.ClarityDbContext dbContext)
    {
        var httpClient = new HttpClient(new FixtureHttpMessageHandler(responder));
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(httpClient),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));

        return new MatchIngestionJob(
            riotClient, new AccountRepository(dbContext), new MatchRepository(dbContext),
            new NoOpLimiter(), new MatchIngestionOptions(), NullLogger<MatchIngestionJob>.Instance);
    }

    private sealed class NoOpLimiter : Clarity.Ingestion.RateLimiting.ITokenBucketLimiter
    {
        public Task WaitForSlotAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void ReportRateLimited(TimeSpan? retryAfter) { }
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_SeededAccount_InsertsExactRowCount_AndIsIdempotentOnRerun()
    {
        var accountId = await SeedAccountAsync();

        await using (var dbContext = fixture.CreateDbContext())
        {
            var job = BuildJob(request => StandardResponder(request), dbContext);
            var result = await job.IngestRecentMatchesAsync(accountId, count: 3);
            Assert.Equal(3, result.NewMatchesIngested);
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            Assert.Equal(3, await dbContext.Matches.CountAsync());
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            var job = BuildJob(request => StandardResponder(request), dbContext);
            var result = await job.IngestRecentMatchesAsync(accountId, count: 3);
            Assert.Equal(0, result.NewMatchesIngested);
            Assert.Equal(3, result.AlreadyIngested);
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            Assert.Equal(3, await dbContext.Matches.CountAsync());
        }
    }

    [Fact]
    public async Task IngestRecentMatchesAsync_CancelledAfterFirstMatch_LeavesNoPartialRowForTheSecondMatch()
    {
        var accountId = await SeedAccountAsync();
        using var cts = new CancellationTokenSource();

        HttpResponseMessage Responder(HttpRequestMessage request) => StandardResponder(request, onMatchDetailRequested: matchId =>
        {
            if (matchId == MatchIds[1])
            {
                cts.Cancel();
            }
        });

        await using var dbContext = fixture.CreateDbContext();
        var job = BuildJob(Responder, dbContext);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => job.IngestRecentMatchesAsync(accountId, count: 3, cts.Token));

        await using var verifyDbContext = fixture.CreateDbContext();
        var matches = await verifyDbContext.Matches.ToListAsync();

        Assert.Single(matches);
        Assert.Equal(MatchIds[0], matches[0].RiotMatchId);
    }
}
```

- [ ] **Step 3: Run**

Run: `dotnet test tests/Clarity.Api.IntegrationTests/Clarity.Api.IntegrationTests.csproj`
Expected: requires Docker — if unavailable in this environment, confirm the failure shape is exactly the pre-existing `DockerUnavailableException` (Phases 4/5 baseline), per the user's explicit instruction not to chase that. If Docker is available, both tests must pass.

- [ ] **Step 4: Commit**

```bash
git add tests/Clarity.Api.IntegrationTests/Fakes/FixtureHttpMessageHandler.cs tests/Clarity.Api.IntegrationTests/MatchIngestion/
git commit -m "test(api): integration tests for match ingestion idempotency and mid-batch cancellation"
```

---

## Task 7: Full-solution validation

- [ ] **Step 1:** `dotnet build Clarity.sln` — 0 errors, 0 warnings.
- [ ] **Step 2:** `dotnet test Clarity.sln` — `Clarity.Ingestion.Tests`: 24/24. `Clarity.Api.IntegrationTests`: pass if Docker available; otherwise confirm exactly the known `DockerUnavailableException` shape, not a new failure kind.
- [ ] **Step 3:** `dotnet format --verify-no-changes` (run `dotnet format` first if needed, then rebuild/re-test to confirm no behavior change from formatting).
- [ ] **Step 4:** Acceptance criteria walkthrough (Master Plan Feature 3):
  - "Ingesting 20 matches costs ≈42 requests, completes without exceeding configured limits" → compute from `MatchIngestionJobTests`/integration test request counts; report actual math in the final summary.
  - "Re-running ingestion ingests zero duplicate matches" → `MatchIngestionJobIntegrationTests.IngestRecentMatchesAsync_SeededAccount_InsertsExactRowCount_AndIsIdempotentOnRerun`.
  - "A simulated 429 mid-batch does not abort the batch" → `MatchIngestionJobTests.IngestRecentMatchesAsync_RateLimitedOnSecondMatch_RetriesAndIngestsBoth`.
  - "Raw payloads never mutated after insert" → structural: `IMatchRepository` has no update method for raw JSON at all (Task 2) — there is no code path to attempt.
- [ ] **Step 5:** Start the docker-compose stack (`docker compose -f infrastructure/docker-compose.yml up --build worker postgres redis`, or the equivalent full-stack command) and tail `worker` logs for the Hangfire recurring-job registration / `BackgroundJobServer` startup line. If Docker is unavailable in this environment (established Phase 4/5/6 limitation), state that plainly rather than fabricating log output.

## Self-Review Notes

- **Spec coverage:** all 5 implementation steps from the master plan Feature 3 section map onto a task above; both disclosed compromises (raw-JSON fidelity, client-side ranked filtering) are named up front in Global Constraints, not discovered mid-build.
- **Type consistency:** `ITokenBucketLimiter` used identically by `MatchIngestionJob` (Task 3) and both test doubles (`NoOpTokenBucketLimiter`, real `TokenBucketLimiter` in its own tests). `IMatchRepository.AddAsync`'s new 4-arg signature is used identically everywhere (Task 2 declares it, Task 3's `MatchIngestionJob` and both test tiers call it the same way). `MatchIngestionResult`'s field names match between `MatchIngestionJob`'s construction and every test's assertions.
