namespace Clarity.Contracts.Analysis;

/// <summary>
/// State of one asynchronous run, returned with 202 by POST /api/v1/accounts/{id}/ingest and
/// POST /api/v1/analysis/run, and with 200 by GET /api/v1/analysis/{id}.
/// <para>
/// <see cref="Kind"/>: Sync | Recompute. <see cref="Status"/>: Queued | Fetching | Analyzing (active),
/// Completed | PartiallyCompleted | Failed (terminal). <see cref="CurrentStep"/>: FetchingMatchList |
/// FetchingMatches | AnalyzingMatches | ComputingProfile | ComputingPatterns |
/// ComputingChampionRecommendations, null while queued and once ended.
/// </para>
/// <para>
/// Counters: <see cref="MatchesTotal"/> is the number of match ids Riot returned (null until known, and
/// always for Recompute). During Fetching, MatchesFetched + MatchesSkipped + fetch failures grows to
/// MatchesTotal. <see cref="MatchesToAnalyze"/> is null until analysis starts; MatchesAnalyzed + analysis
/// failures grows to it. <see cref="MatchesFailed"/> counts both kinds of match failure; each one is listed
/// in <see cref="Failures"/>, together with failed player-level steps.
/// </para>
/// <para>
/// <see cref="ErrorCode"/> is set only when Failed. <see cref="ErrorSummary"/> is a short, user-safe,
/// localized sentence when Failed or PartiallyCompleted, otherwise null.
/// </para>
/// </summary>
public sealed record AnalysisRunResponse(
    Guid RunId,
    Guid? AccountId,
    string Kind,
    string Status,
    string? CurrentStep,
    int? MatchesTotal,
    int MatchesFetched,
    int MatchesSkipped,
    int? MatchesToAnalyze,
    int MatchesAnalyzed,
    int MatchesFailed,
    IReadOnlyList<AnalysisRunFailureResponse> Failures,
    string? ErrorCode,
    string? ErrorSummary,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? CompletedAtUtc);

/// <summary><see cref="Stage"/>: FetchMatch | AnalyzeMatch | Profile | Patterns | ChampionRecommendations. <see cref="RiotMatchId"/> is null for the player-level stages.</summary>
public sealed record AnalysisRunFailureResponse(string Stage, string? RiotMatchId);
