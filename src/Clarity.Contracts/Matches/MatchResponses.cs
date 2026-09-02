namespace Clarity.Contracts.Matches;

/// <summary>One row of GET /api/v1/matches — the caller's own participation summary for one match.</summary>
public sealed record MatchSummaryResponse(
    Guid MatchId, string RiotMatchId, DateTimeOffset GameStartUtc, int DurationSeconds,
    int QueueId, int ChampionId, string ChampionName, string Role, bool Win);

/// <summary>GET /api/v1/matches/{id} — full match facts plus the caller's own participant row.</summary>
public sealed record MatchDetailResponse(
    Guid MatchId, string RiotMatchId, string GameVersion, DateTimeOffset GameStartUtc, int DurationSeconds,
    int QueueId, Guid ParticipantId, int ChampionId, string ChampionName, int TeamId, string Role, bool Win);
