using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Persistence.Locking;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Analysis;
using Clarity.Worker.Profile;

namespace Clarity.Worker.IntegrationTests.Jobs;

public sealed record RunSnapshot(
    AnalysisRunStatus Status, AnalysisRunStep? Step, int? Total, int Fetched, int Skipped, int? ToAnalyze, int Analyzed, int Failed);

/// <summary>Keeps one stored copy per run and records every successful write, so tests can assert the exact transitions.</summary>
public sealed class InMemoryAnalysisRunRepository : IAnalysisRunRepository
{
    private readonly Dictionary<Guid, AnalysisRun> stored = [];

    public List<RunSnapshot> Snapshots { get; } = [];

    /// <summary>Simulates another process ending the run (e.g. the API marking it interrupted) after this many writes.</summary>
    public int? EndRunAfterWrites { get; set; }

    public AnalysisRun Stored(Guid id) => stored[id];

    public void Seed(AnalysisRun run) => stored[run.Id] = Clone(run);

    public Task<AnalysisRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(stored.TryGetValue(id, out var run) ? Clone(run) : null);

    public Task<AnalysisRun?> GetActiveForAccountAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        Task.FromResult(stored.Values.Where(r => r.IsActive && r.AccountId == accountId).Select(Clone).SingleOrDefault());

    public Task<AnalysisRun?> GetActiveRecomputeForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(stored.Values.Where(r => r.IsActive && r.PlayerId == playerId && r.Kind == AnalysisRunKind.Recompute).Select(Clone).SingleOrDefault());

    public Task<bool> TryAddAsync(AnalysisRun run, CancellationToken cancellationToken = default)
    {
        Seed(run);
        return Task.FromResult(true);
    }

    public Task<bool> SaveProgressAsync(AnalysisRun run, CancellationToken cancellationToken = default)
    {
        if (EndRunAfterWrites is { } limit && Snapshots.Count >= limit && stored[run.Id].IsActive)
        {
            stored[run.Id].Status = AnalysisRunStatus.Failed;
            stored[run.Id].ErrorCode = AnalysisRunErrorCode.Interrupted;
        }

        if (!stored[run.Id].IsActive)
        {
            return Task.FromResult(false);
        }

        stored[run.Id] = Clone(run);
        Snapshots.Add(new RunSnapshot(run.Status, run.CurrentStep, run.MatchesTotal, run.MatchesFetched, run.MatchesSkipped, run.MatchesToAnalyze, run.MatchesAnalyzed, run.MatchesFailed));
        return Task.FromResult(true);
    }

    public Task<bool> MarkFailedAsync(Guid id, AnalysisRunErrorCode errorCode, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        if (!stored[id].IsActive)
        {
            return Task.FromResult(false);
        }

        stored[id].Status = AnalysisRunStatus.Failed;
        stored[id].ErrorCode = errorCode;
        stored[id].CompletedAtUtc = nowUtc;
        return Task.FromResult(true);
    }

    private static AnalysisRun Clone(AnalysisRun r) => new()
    {
        Id = r.Id,
        PlayerId = r.PlayerId,
        AccountId = r.AccountId,
        Kind = r.Kind,
        RequestedMatchCount = r.RequestedMatchCount,
        Status = r.Status,
        CurrentStep = r.CurrentStep,
        MatchesTotal = r.MatchesTotal,
        MatchesFetched = r.MatchesFetched,
        MatchesSkipped = r.MatchesSkipped,
        MatchesToAnalyze = r.MatchesToAnalyze,
        MatchesAnalyzed = r.MatchesAnalyzed,
        MatchesFailed = r.MatchesFailed,
        Failures = r.Failures.ToList(),
        ErrorCode = r.ErrorCode,
        CreatedAtUtc = r.CreatedAtUtc,
        StartedAtUtc = r.StartedAtUtc,
        UpdatedAtUtc = r.UpdatedAtUtc,
        CompletedAtUtc = r.CompletedAtUtc,
    };
}

/// <summary>Replays a scripted match list through the progress sink, or throws before the list (the match-id call failing).</summary>
public sealed class ScriptedMatchIngestionJob : IMatchIngestionJob
{
    public int AlreadyStored { get; init; }
    public List<(string RiotMatchId, MatchFetchOutcome Outcome)> NewMatches { get; init; } = [];
    public Exception? ThrowBeforeList { get; init; }
    public List<(Guid AccountId, int Count)> Calls { get; } = [];

    public async Task<MatchIngestionResult> IngestRecentMatchesAsync(
        Guid accountId, int count = 20, CancellationToken cancellationToken = default, IMatchIngestionProgress? progress = null)
    {
        Calls.Add((accountId, count));
        if (ThrowBeforeList is not null)
        {
            throw ThrowBeforeList;
        }

        await progress!.MatchListFetchedAsync(AlreadyStored + NewMatches.Count, AlreadyStored, cancellationToken);
        foreach (var (riotMatchId, outcome) in NewMatches)
        {
            await progress.MatchProcessedAsync(riotMatchId, outcome, cancellationToken);
        }

        return new MatchIngestionResult(
            AlreadyStored + NewMatches.Count,
            NewMatches.Count(m => m.Outcome == MatchFetchOutcome.Stored),
            AlreadyStored,
            NewMatches.Count(m => m.Outcome == MatchFetchOutcome.SkippedNotRanked),
            NewMatches.Count(m => m.Outcome == MatchFetchOutcome.SkippedNotFound),
            [],
            [],
            NewMatches.Where(m => m.Outcome == MatchFetchOutcome.Failed).Select(m => m.RiotMatchId).ToList());
    }
}

public sealed class FakeAccountRepository : IAccountRepository
{
    public List<Account> Accounts { get; } = [];

    public Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Accounts.SingleOrDefault(a => a.Id == id));

    public Task<List<Account>> GetAllByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Accounts.Where(a => a.PlayerId == playerId).ToList());

    public Task<Account?> GetByPuuidAsync(string puuid, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<Account?> GetByPlayerAndRegionAsync(Guid playerId, string region, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task AddAsync(Account account, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task UpdateAsync(Account account, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

public sealed class FakePendingMatchRepository : IMatchRepository
{
    public List<PendingAnalysisMatch> Pending { get; init; } = [];
    public List<IReadOnlyCollection<Guid>> RequestedAccountIds { get; } = [];

    public Task<List<PendingAnalysisMatch>> GetPendingAnalysisForAccountsAsync(
        IReadOnlyCollection<Guid> accountIds, AnalysisEngineVersions versions, CancellationToken cancellationToken = default)
    {
        RequestedAccountIds.Add(accountIds);
        return Task.FromResult(Pending.ToList());
    }

    public Task<Match?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<Match?> GetByRiotMatchIdAsync(string riotMatchId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<HashSet<string>> GetExistingRiotMatchIdsAsync(IEnumerable<string> riotMatchIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<List<Guid>> GetIdsWithUnanalyzedParticipantsAsync(AnalysisEngineVersions versions, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<string?> GetRawMatchJsonAsync(Guid matchId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<List<PlayerMatchRecord>> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task AddAsync(Match match, string rawMatchJson, string rawTimelineJson, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

public sealed class FakeOrchestrator : IAnalysisPipelineOrchestrator
{
    public HashSet<Guid> FailingMatchIds { get; init; } = [];
    public bool FailPatterns { get; init; }
    public Exception? ThrowOnAnalyze { get; init; }
    public List<Guid> AnalyzedMatchIds { get; } = [];
    public List<Guid> PatternPlayerIds { get; } = [];

    public Task<bool> ReconstructAndPersistAsync(Guid matchId, CancellationToken cancellationToken = default)
    {
        if (ThrowOnAnalyze is not null)
        {
            throw ThrowOnAnalyze;
        }

        if (FailingMatchIds.Contains(matchId))
        {
            throw new InvalidOperationException("Simulated analysis failure.");
        }

        AnalyzedMatchIds.Add(matchId);
        return Task.FromResult(true);
    }

    public Task RecomputePatternsForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        PatternPlayerIds.Add(playerId);
        return FailPatterns ? throw new InvalidOperationException("Simulated pattern failure.") : Task.CompletedTask;
    }

    public Task RecomputePatternsForAllPlayersAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

public sealed class FakeProfileCalculator : IPlayerProfileCalculator
{
    public List<Guid> Calls { get; } = [];

    public Task<bool> RecomputeAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        Calls.Add(playerId);
        return Task.FromResult(true);
    }

    public Task<(Clarity.ChampionAdvisor.Models.PerformanceProfileResult Performance, Clarity.ChampionAdvisor.Models.StyleProfileResult Style)?> ComputeProfilesAsync(
        Guid playerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

public sealed class FakeChampionRecommendationCalculator : IChampionRecommendationCalculator
{
    public List<(Guid PlayerId, string Locale)> Calls { get; } = [];

    public Task<bool> RecomputeAsync(Guid playerId, string locale = "en", CancellationToken cancellationToken = default)
    {
        Calls.Add((playerId, locale));
        return Task.FromResult(true);
    }
}

public sealed class FakePlayerRepository(string preferredLocale) : IPlayerRepository
{
    public Task<string> GetPreferredLocaleAsync(Guid playerId, CancellationToken cancellationToken = default) => Task.FromResult(preferredLocale);

    public Task<Player?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<Player?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task AddAsync(Player player, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task SetPreferredLocaleAsync(Guid playerId, string locale, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

public sealed class NoOpAdvisoryLock : IAdvisoryLock
{
    public List<string> Acquired { get; } = [];

    public Task<IAsyncDisposable> AcquireAsync(string key, CancellationToken cancellationToken = default)
    {
        Acquired.Add(key);
        return Task.FromResult<IAsyncDisposable>(new Released());
    }

    private sealed class Released : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
