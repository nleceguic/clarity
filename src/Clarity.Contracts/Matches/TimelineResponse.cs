namespace Clarity.Contracts.Matches;

/// <summary>
/// GET /api/v1/matches/{id}/timeline. <see cref="IsAvailable"/> is false (with
/// <see cref="UnavailableReason"/> set) when the match's reconstructed timeline hasn't been computed
/// yet — the same "activates automatically once upstream data exists" gap documented since Phase 8,
/// never silently returned as an empty-but-"available" timeline.
/// </summary>
public sealed record TimelineResponse(
    bool IsAvailable,
    string? UnavailableReason,
    string? EngineVersion,
    IReadOnlyList<ParticipantFrameSeriesResponse>? ParticipantFrameSeries,
    IReadOnlyList<TimelineEventResponse>? Events);

public sealed record ParticipantFrameSeriesResponse(
    int ParticipantId, int ChampionId, string ChampionName, int TeamId, string TeamPosition,
    IReadOnlyList<ParticipantFrameResponse> Frames);

public sealed record ParticipantFrameResponse(
    long Timestamp, int CurrentGold, int TotalGold, int Level, int Xp, int MinionsKilled, int JungleMinionsKilled);

/// <summary>
/// One normalized Timeline-V5 event. <see cref="Details"/> carries every field specific to the
/// event's own subtype (kill participants, monster type, ward type, ...) as a plain property bag
/// rather than one DTO per Clarity.Analysis event subtype — the events are already fully-typed,
/// engine-internal facts (Spec §8.2), and this pass-through keeps the API contract stable even as
/// new normalized event subtypes are added on the analysis side.
/// </summary>
public sealed record TimelineEventResponse(long Timestamp, string Type, IReadOnlyDictionary<string, object?> Details);
