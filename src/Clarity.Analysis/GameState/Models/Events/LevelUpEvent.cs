namespace Clarity.Analysis.GameState.Models.Events;

public sealed record LevelUpEvent : NormalizedGameEvent
{
    public required int ParticipantId { get; init; }
    public required int Level { get; init; }
}
