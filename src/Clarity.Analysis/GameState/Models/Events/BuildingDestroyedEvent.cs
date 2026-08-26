namespace Clarity.Analysis.GameState.Models.Events;

public sealed record BuildingDestroyedEvent : NormalizedGameEvent
{
    public required int TeamId { get; init; }
    public required string BuildingType { get; init; }
    public required string LaneType { get; init; }
    public string? TowerType { get; init; }
    public required int KillerId { get; init; }
    public required IReadOnlyList<int> AssistingParticipantIds { get; init; }
    public required Position Position { get; init; }
}
