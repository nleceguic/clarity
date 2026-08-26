namespace Clarity.Analysis.GameState.Models.Events;

public sealed record WardPlacedEvent : NormalizedGameEvent
{
    public required string WardType { get; init; }
    public required int CreatorId { get; init; }
}
