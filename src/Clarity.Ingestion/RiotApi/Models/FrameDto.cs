using Clarity.Ingestion.RiotApi.Models.Events;

namespace Clarity.Ingestion.RiotApi.Models;

public sealed record FrameDto
{
    public required long Timestamp { get; init; }

    /// <summary>Keyed by participant id as a string ("1".."10"), matching Riot's raw JSON object keys.</summary>
    public required IReadOnlyDictionary<string, ParticipantFrameDto> ParticipantFrames { get; init; }

    public required IReadOnlyList<GameEventDto> Events { get; init; }
}
