namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record ItemPurchasedEventDto : GameEventDto
{
    public required int ParticipantId { get; init; }

    public required int ItemId { get; init; }
}
