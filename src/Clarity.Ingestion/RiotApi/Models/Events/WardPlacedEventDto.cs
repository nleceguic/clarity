namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record WardPlacedEventDto : GameEventDto
{
    public required string WardType { get; init; }

    public required int CreatorId { get; init; }
}
