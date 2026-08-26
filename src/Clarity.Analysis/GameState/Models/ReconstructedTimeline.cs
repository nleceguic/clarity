using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.GameState.Models;

/// <summary>The output of GameStateReconstructor.Reconstruct — chronological, typed, queryable. Every later analysis engine (Phase 8+) consumes this, never raw JSON.</summary>
public sealed record ReconstructedTimeline
{
    public required string RiotMatchId { get; init; }
    public required string GameVersion { get; init; }
    public required int QueueId { get; init; }
    public required long FrameIntervalMs { get; init; }
    public required IReadOnlyList<ParticipantFrameSeries> ParticipantFrameSeries { get; init; }
    public required IReadOnlyList<NormalizedGameEvent> Events { get; init; }
}
