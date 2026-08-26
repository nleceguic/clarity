namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record SkillLevelUpEventDto : GameEventDto
{
    public required int ParticipantId { get; init; }

    public required int SkillSlot { get; init; }

    public required string LevelUpType { get; init; }
}
