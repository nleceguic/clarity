namespace Clarity.Domain.Entities;

/// <summary>A per-minute, per-participant snapshot (gold/xp/CS/level/position) from the Timeline API.</summary>
public sealed record GameState
{
    public required Guid Id { get; init; }
    public required Guid TimelineId { get; init; }
    public required Guid ParticipantId { get; init; }
    public required int TimestampMs { get; init; }
    public required int Gold { get; init; }
    public required int Xp { get; init; }
    public required int Cs { get; init; }
    public required int Level { get; init; }
    public int? PositionX { get; init; }
    public int? PositionY { get; init; }
}
