using System.Text.Json;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.Knowledge.Models;
using Clarity.Domain.Entities;

namespace Clarity.Analysis.Knowledge;

/// <summary>
/// The persistence boundary of the Player Knowledge Engine, shared by the Worker's analysis pipeline
/// and its knowledge backfill so both store exactly the same rows.
/// </summary>
public static class KnowledgeStateRows
{
    /// <summary>
    /// Every timestamp knowledge is persisted at for one observer: each of their frame boundaries plus
    /// each decision point's exact timestamp. Decision timestamps are needed so a decision's knowledge
    /// snapshot can be read back as computed, never approximated from the preceding frame. The engine
    /// evaluates each timestamp independently, so adding timestamps never changes the frame rows.
    /// </summary>
    public static IReadOnlyList<long> QueryTimestamps(ParticipantFrameSeries observerSeries, IEnumerable<long> decisionTimestamps) =>
        observerSeries.Frames
            .Select(f => f.Timestamp)
            .Concat(decisionTimestamps)
            .Distinct()
            .OrderBy(t => t)
            .ToList();

    public static PlayerKnowledgeState ToEntity(KnowledgeObservation observation, Guid participantId) => new()
    {
        Id = Guid.NewGuid(),
        ParticipantId = participantId,
        TimestampMs = (int)observation.Timestamp,
        Subject = observation.Subject,
        State = observation.Observation.State,
        ValueJson = observation.Details is null ? null : JsonSerializer.Serialize(observation.Details),
        Confidence = observation.Observation.Confidence,
        Source = observation.Observation.Source,
        EngineVersion = PlayerKnowledgeEngine.CurrentEngineVersion,
    };
}
