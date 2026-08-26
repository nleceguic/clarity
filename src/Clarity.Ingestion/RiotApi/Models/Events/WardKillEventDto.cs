namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record WardKillEventDto : GameEventDto
{
    public required string WardType { get; init; }

    public required int KillerId { get; init; }
}
