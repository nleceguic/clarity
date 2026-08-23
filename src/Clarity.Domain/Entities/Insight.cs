using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Domain.Entities;

/// <summary>
/// A structured, already-labelled fact surfaced to the AI Coach (Spec §19.1) — the AI Coach is
/// only ever given already-computed Insight/Pattern/Decision objects, never raw Timeline data,
/// and every claim it makes must cite one of these by <see cref="Id"/> (Spec §19.2).
/// </summary>
public sealed record Insight
{
    public required Guid Id { get; init; }
    public required Guid MatchId { get; init; }
    public required Guid ParticipantId { get; init; }
    public Guid? DecisionPointId { get; init; }
    public required string Summary { get; init; }
    public required MetricClassification Classification { get; init; }
    public required Confidence Confidence { get; init; }
    public required EngineVersion EngineVersion { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
}
