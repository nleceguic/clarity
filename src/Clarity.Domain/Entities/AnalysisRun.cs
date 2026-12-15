using Clarity.Domain.Enums;

namespace Clarity.Domain.Entities;

/// <summary>
/// One asynchronous sync or recompute, created by the API and executed by the Worker. Persisted so its
/// progress survives restarts and can be polled from any API instance. At most one active run exists per
/// account (Sync) and per player (Recompute), enforced by partial unique indexes.
/// </summary>
public sealed class AnalysisRun
{
    public required Guid Id { get; init; }
    public required Guid PlayerId { get; init; }

    /// <summary>The account a Sync run fetches for. Null for Recompute runs, which cover all of the player's accounts.</summary>
    public Guid? AccountId { get; init; }

    public required AnalysisRunKind Kind { get; init; }

    /// <summary>How many recent match ids a Sync run asks Riot for. 0 for Recompute runs.</summary>
    public required int RequestedMatchCount { get; init; }

    public AnalysisRunStatus Status { get; set; }
    public AnalysisRunStep? CurrentStep { get; set; }

    /// <summary>Match ids Riot returned for the account. Null until the match list is fetched, and always for Recompute runs.</summary>
    public int? MatchesTotal { get; set; }

    /// <summary>Matches from that list now stored in Clarity: fetched by this run or stored before it.</summary>
    public int MatchesFetched { get; set; }

    /// <summary>Matches from that list that are not ranked or that Riot no longer serves. Not failures.</summary>
    public int MatchesSkipped { get; set; }

    /// <summary>Matches with at least one of the run's participants still unanalyzed. Null until analysis starts.</summary>
    public int? MatchesToAnalyze { get; set; }

    public int MatchesAnalyzed { get; set; }

    /// <summary>Distinct matches that failed to fetch or to analyze. Each one is also in <see cref="Failures"/>.</summary>
    public int MatchesFailed { get; set; }

    public IReadOnlyList<AnalysisRunFailure> Failures { get; set; } = [];

    /// <summary>Set only when <see cref="Status"/> is <see cref="AnalysisRunStatus.Failed"/>.</summary>
    public AnalysisRunErrorCode? ErrorCode { get; set; }

    public required DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public required DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }

    public static readonly IReadOnlyList<AnalysisRunStatus> ActiveStatuses =
        [AnalysisRunStatus.Queued, AnalysisRunStatus.Fetching, AnalysisRunStatus.Analyzing];

    public bool IsActive => ActiveStatuses.Contains(Status);
}

/// <summary>A failure the run continued past. <see cref="RiotMatchId"/> is null for player-level stages.</summary>
public sealed record AnalysisRunFailure(AnalysisRunFailureStage Stage, string? RiotMatchId);
