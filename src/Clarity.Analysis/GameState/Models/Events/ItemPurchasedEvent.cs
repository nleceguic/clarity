namespace Clarity.Analysis.GameState.Models.Events;

public sealed record ItemPurchasedEvent : NormalizedGameEvent
{
    public required int ParticipantId { get; init; }
    public required int ItemId { get; init; }
}
