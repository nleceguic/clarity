using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.GameState.Raw;

internal sealed class RawFrameDto
{
    public required long Timestamp { get; init; }
    public required IReadOnlyDictionary<string, RawParticipantFrameDto> ParticipantFrames { get; init; }
    public required IReadOnlyList<NormalizedGameEvent> Events { get; init; }
}

internal sealed class RawParticipantFrameDto
{
    public required int ParticipantId { get; init; }
    public RawPositionDto? Position { get; init; }
    public required int CurrentGold { get; init; }
    public required int TotalGold { get; init; }
    public required int Level { get; init; }
    public required int Xp { get; init; }
    public required int MinionsKilled { get; init; }
    public required int JungleMinionsKilled { get; init; }
    public RawDamageStatsDto? DamageStats { get; init; }
}

internal sealed class RawDamageStatsDto
{
    public int? TotalDamageDoneToChampions { get; init; }
}

internal sealed class RawPositionDto
{
    public required int X { get; init; }
    public required int Y { get; init; }
}
