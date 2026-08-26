namespace Clarity.Analysis.GameState.Models.Events;

public sealed record WardKilledEvent : NormalizedGameEvent
{
    public required string WardType { get; init; }
    public required int KillerId { get; init; }
}
