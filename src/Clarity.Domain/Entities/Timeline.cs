namespace Clarity.Domain.Entities;

/// <summary>
/// The chronological, queryable event stream for a <see cref="Match"/> (Spec §10.3 step 3).
/// 1—N <see cref="GameEvent"/>; 1—N <see cref="GameState"/> snapshot (per minute, per participant).
/// </summary>
public sealed record Timeline
{
    public required Guid Id { get; init; }
    public required Guid MatchId { get; init; }
    public required int FrameIntervalMs { get; init; }
    public IReadOnlyList<GameEvent> GameEvents { get; init; } = [];
    public IReadOnlyList<GameState> GameStates { get; init; } = [];
}
