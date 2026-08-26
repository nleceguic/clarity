namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>Match-V5 timeline-by-id response (Spec §8.1) — per-minute frames plus a discrete event stream.</summary>
public sealed record MatchTimelineDto
{
    public required TimelineMetadataDto Metadata { get; init; }

    public required TimelineInfoDto Info { get; init; }
}

public sealed record TimelineMetadataDto
{
    public required string DataVersion { get; init; }

    public required string MatchId { get; init; }

    public required IReadOnlyList<string> Participants { get; init; }
}

public sealed record TimelineInfoDto
{
    public required long FrameInterval { get; init; }

    public required long GameId { get; init; }

    public required IReadOnlyList<TimelineParticipantDto> Participants { get; init; }

    public required IReadOnlyList<FrameDto> Frames { get; init; }
}

public sealed record TimelineParticipantDto
{
    public required int ParticipantId { get; init; }

    public required string Puuid { get; init; }
}
