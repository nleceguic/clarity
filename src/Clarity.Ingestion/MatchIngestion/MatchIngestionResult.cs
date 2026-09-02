namespace Clarity.Ingestion.MatchIngestion;

public sealed record MatchIngestionResult(
    int CandidateMatchIds,
    int NewMatchesIngested,
    int AlreadyIngested,
    int SkippedNonRanked,
    int SkippedNotFound,
    IReadOnlyList<Guid> NewlyIngestedMatchIds);
