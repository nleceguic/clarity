namespace Clarity.Domain.Enums;

/// <summary>What an <see cref="Entities.AnalysisRun"/> covers.</summary>
public enum AnalysisRunKind
{
    /// <summary>Fetch the account's recent matches from Riot, then analyze them and recompute the player's aggregates.</summary>
    Sync,

    /// <summary>No Riot calls: analyze whatever is still pending for the player's accounts and recompute the player's aggregates.</summary>
    Recompute,
}

/// <summary>
/// Queued → Fetching (Sync only) → Analyzing → Completed | PartiallyCompleted | Failed.
/// Queued, Fetching and Analyzing are active; the other three are terminal.
/// </summary>
public enum AnalysisRunStatus
{
    Queued,
    Fetching,
    Analyzing,
    Completed,
    Failed,
    PartiallyCompleted,
}

public enum AnalysisRunStep
{
    FetchingMatchList,
    FetchingMatches,
    AnalyzingMatches,
    ComputingProfile,

    /// <summary>Patterns, their root causes and prevention rules.</summary>
    ComputingPatterns,
    ComputingChampionRecommendations,
}

/// <summary>Where a run recorded a failure that it continued past.</summary>
public enum AnalysisRunFailureStage
{
    FetchMatch,
    AnalyzeMatch,
    Profile,
    Patterns,
    ChampionRecommendations,
}

/// <summary>Why a run ended as <see cref="AnalysisRunStatus.Failed"/>. Stable codes; the API localizes them.</summary>
public enum AnalysisRunErrorCode
{
    RiotApiUnavailable,

    /// <summary>Riot answered 401/403: the server's API key is missing, expired or revoked.</summary>
    RiotApiKeyRejected,
    RiotDataUnreadable,
    AccountNotFound,
    AllMatchesFailed,

    /// <summary>The run stopped reporting progress (worker restarted or lost the job) and a newer request replaced it.</summary>
    Interrupted,

    /// <summary>The API created the run but could not hand it to the worker.</summary>
    EnqueueFailed,
    Internal,
}
