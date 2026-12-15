namespace Clarity.Ingestion.MatchIngestion;

/// <summary>
/// <see cref="LinkedExistingMatchIds"/>: matches that were already stored (ingested through another
/// linked account) in which this account now got its own participant row. Like
/// <see cref="NewlyIngestedMatchIds"/>, they still need analysis for that participant.
/// <see cref="FailedRiotMatchIds"/>: new matches whose fetch failed; nothing was stored for them.
/// </summary>
public sealed record MatchIngestionResult(
    int CandidateMatchIds,
    int NewMatchesIngested,
    int AlreadyIngested,
    int SkippedNonRanked,
    int SkippedNotFound,
    IReadOnlyList<Guid> NewlyIngestedMatchIds,
    IReadOnlyList<Guid> LinkedExistingMatchIds,
    IReadOnlyList<string> FailedRiotMatchIds);
