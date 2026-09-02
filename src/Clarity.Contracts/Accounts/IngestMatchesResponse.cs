namespace Clarity.Contracts.Accounts;

/// <summary>Mirrors <c>Clarity.Ingestion.MatchIngestion.MatchIngestionResult</c> — plain counts, no probability/score fields.</summary>
public sealed record IngestMatchesResponse(
    int CandidateMatchIds,
    int NewMatchesIngested,
    int AlreadyIngested,
    int SkippedNonRanked,
    int SkippedNotFound,
    int MatchesAnalyzed);
