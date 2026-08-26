namespace Clarity.Analysis.GameState.Models.Events;

public sealed record SkillLevelUpEvent : NormalizedGameEvent
{
    public required int ParticipantId { get; init; }
    public required int SkillSlot { get; init; }
    public required string LevelUpType { get; init; }
}
