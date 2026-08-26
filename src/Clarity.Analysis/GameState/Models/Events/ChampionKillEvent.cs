namespace Clarity.Analysis.GameState.Models.Events;

public sealed record ChampionKillEvent : NormalizedGameEvent
{
    public required int KillerId { get; init; }
    public required int VictimId { get; init; }
    public required IReadOnlyList<int> AssistingParticipantIds { get; init; }
    public required Position Position { get; init; }
    public required int Bounty { get; init; }
    public required int KillStreakLength { get; init; }
}
