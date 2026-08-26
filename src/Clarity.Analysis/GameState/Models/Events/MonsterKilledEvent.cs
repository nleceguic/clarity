namespace Clarity.Analysis.GameState.Models.Events;

public sealed record MonsterKilledEvent : NormalizedGameEvent
{
    public required int KillerId { get; init; }
    public required int KillerTeamId { get; init; }
    public required string MonsterType { get; init; }
    public string? MonsterSubType { get; init; }
    public required Position Position { get; init; }
}
