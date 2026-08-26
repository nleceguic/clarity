namespace Clarity.Analysis.GameState.Raw;

internal sealed class RawTimelineDto
{
    public required RawTimelineMetadataDto Metadata { get; init; }
    public required RawTimelineInfoDto Info { get; init; }
}

internal sealed class RawTimelineMetadataDto
{
    public required string MatchId { get; init; }
}

internal sealed class RawTimelineInfoDto
{
    public required long FrameInterval { get; init; }
    public required IReadOnlyList<RawFrameDto> Frames { get; init; }
}
