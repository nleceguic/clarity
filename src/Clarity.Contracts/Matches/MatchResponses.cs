namespace Clarity.Contracts.Matches;

/// <summary>
/// One row of GET /api/v1/matches — the caller's own participation summary for one match.
/// <see cref="DecisionCount"/> is null while the match has not been analyzed, and 0 when the analysis
/// found no decision points. <see cref="QualityDistribution"/> lists only the levels that occur, from
/// Critical to Excellent. <see cref="QualityConfidence"/> is the mean classification confidence of the
/// counted decisions, null when there are none.
/// </summary>
public sealed record MatchSummaryResponse(
    Guid MatchId, string RiotMatchId, DateTimeOffset GameStartUtc, int DurationSeconds,
    int QueueId, int ChampionId, string ChampionName, string Role, bool Win,
    int? DecisionCount, IReadOnlyList<QualityLevelCountResponse> QualityDistribution, decimal? QualityConfidence);

/// <summary>How many of a match's decisions were classified at one decision-quality level.</summary>
public sealed record QualityLevelCountResponse(string QualityLevel, int Count);

/// <summary>GET /api/v1/matches/{id} — full match facts plus the caller's own participant row.</summary>
public sealed record MatchDetailResponse(
    Guid MatchId, string RiotMatchId, string GameVersion, DateTimeOffset GameStartUtc, int DurationSeconds,
    int QueueId, Guid ParticipantId, int ChampionId, string ChampionName, int TeamId, string Role, bool Win);
