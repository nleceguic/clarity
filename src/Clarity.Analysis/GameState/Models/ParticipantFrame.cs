namespace Clarity.Analysis.GameState.Models;

/// <summary>
/// One participant's snapshot at one Timeline-V5 frame boundary (~1/minute — Spec §8.2: this is
/// the actual granularity Riot provides; nothing between frames is fabricated or interpolated).
/// </summary>
public sealed record ParticipantFrame
{
    public required long Timestamp { get; init; }
    public Position? Position { get; init; }
    public required int CurrentGold { get; init; }
    public required int TotalGold { get; init; }
    public required int Level { get; init; }
    public required int Xp { get; init; }
    public required int MinionsKilled { get; init; }
    public required int JungleMinionsKilled { get; init; }
}
