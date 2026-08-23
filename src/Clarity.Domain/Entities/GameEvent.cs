namespace Clarity.Domain.Entities;

/// <summary>
/// A single discrete Timeline-V5 event (kill, ward placed/killed, structure destroyed, ...).
/// <see cref="EventType"/> is left as a plain string rather than a closed enum: Riot's event
/// taxonomy is large and versioned, and normalizing it is Phase 2 (Game State Reconstruction)
/// scope, not Phase 1 domain modeling.
/// </summary>
public sealed record GameEvent
{
    public required Guid Id { get; init; }
    public required Guid TimelineId { get; init; }
    public required int TimestampMs { get; init; }
    public required string EventType { get; init; }
    public Guid? ParticipantId { get; init; }
    public int? PositionX { get; init; }
    public int? PositionY { get; init; }
}
