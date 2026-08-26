using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Knowledge.Models;

/// <summary>
/// One row of the Player Knowledge Engine's pure output (Spec §13): what the observing
/// participant could reasonably have known about <see cref="Subject"/> at <see cref="Timestamp"/>.
/// Embeds (rather than duplicates) the existing <see cref="Clarity.Domain.ValueObjects.ObservationState"/>
/// value object (Phase 1) for the State/Source/Confidence epistemic-status triple — that type's
/// name already existed in Clarity.Domain, so this richer per-subject record uses a distinct name
/// to avoid the collision while still reusing it rather than re-declaring the same three fields.
/// </summary>
public sealed record KnowledgeObservation
{
    public required long Timestamp { get; init; }
    public required string Subject { get; init; }
    public required ObservationState Observation { get; init; }

    /// <summary>Free-form detail payload (e.g. last-known position + seconds-ago for a position subject). Serialized to JSON only at the persistence boundary (AnalysisPipelineOrchestrator) — kept as plain data here so this stays a pure function.</summary>
    public IReadOnlyDictionary<string, object?>? Details { get; init; }
}
