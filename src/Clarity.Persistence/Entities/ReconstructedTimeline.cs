namespace Clarity.Persistence.Entities;

/// <summary>
/// Persistence-only entity (deliberately not in Clarity.Domain — this phase's touch list doesn't
/// include Clarity.Domain, and it's a derived/computed artifact, not a core business entity,
/// matching how raw_match_json/raw_timeline_json stayed off the Match domain entity in Phase 6).
/// One row per match — MatchId is both primary key and the FK to matches.id.
/// </summary>
public sealed record ReconstructedTimeline
{
    public required Guid MatchId { get; init; }
    public required string EngineVersion { get; init; }
    public required string ParticipantFramesJson { get; init; }
    public required string NormalizedEventsJson { get; init; }
    public required DateTimeOffset ComputedAtUtc { get; init; }
}
