namespace Clarity.Ingestion.MatchIngestion;

public interface IMatchIngestionJob
{
    /// <summary>
    /// Fetches up to <paramref name="count"/> of the account's most recent match IDs, diffs
    /// against already-persisted riot_match_ids (never re-ingests), and for each new ranked
    /// match, fetches + persists its match and timeline JSON in one insert. Safe to re-run —
    /// idempotent — and safe to cancel mid-batch — every already-returned match is fully
    /// committed, nothing partial is ever left behind. An already-stored match in which this account
    /// has no participant row yet (another linked account ingested it first) gets that row from the
    /// stored raw JSON, with no Riot API call. A match whose fetch fails (Riot error, network error,
    /// unparseable data) is reported in <see cref="MatchIngestionResult.FailedRiotMatchIds"/> and the
    /// batch continues; only a failure to get the match id list itself fails the whole call.
    /// <paramref name="progress"/>, when given, is told about the match list and every new match.
    /// </summary>
    Task<MatchIngestionResult> IngestRecentMatchesAsync(
        Guid accountId, int count = 20, CancellationToken cancellationToken = default, IMatchIngestionProgress? progress = null);
}
