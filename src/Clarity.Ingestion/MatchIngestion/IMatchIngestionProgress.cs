namespace Clarity.Ingestion.MatchIngestion;

/// <summary>What happened to one match id from the account's recent-match list.</summary>
public enum MatchFetchOutcome
{
    Stored,
    SkippedNotRanked,

    /// <summary>Riot returned 404 for the match or its timeline (remade or cancelled game).</summary>
    SkippedNotFound,

    /// <summary>Riot failed (unexpected status, network error, timeout) or returned data that does not parse. Not stored; the next sync retries it.</summary>
    Failed,
}

/// <summary>Receives match-level progress from <see cref="IMatchIngestionJob"/> while it runs. Calls are sequential, never concurrent.</summary>
public interface IMatchIngestionProgress
{
    /// <summary>The match id list came back: <paramref name="candidateCount"/> ids, <paramref name="alreadyStoredCount"/> of them already stored.</summary>
    Task MatchListFetchedAsync(int candidateCount, int alreadyStoredCount, CancellationToken cancellationToken);

    /// <summary>One not-yet-stored match id was processed.</summary>
    Task MatchProcessedAsync(string riotMatchId, MatchFetchOutcome outcome, CancellationToken cancellationToken);
}
