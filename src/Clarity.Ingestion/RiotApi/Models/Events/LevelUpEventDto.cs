namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record LevelUpEventDto : GameEventDto
{
    public required int ParticipantId { get; init; }

    public required int Level { get; init; }
}
