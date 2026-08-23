using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Domain.Entities;

/// <summary>
/// The causal explanation traced back from a <see cref="Pattern"/> (Spec §17.1). Matched via a
/// deterministic rule library first (<see cref="Enums.MetricClassification.Inferred"/>); only when
/// no rule matches with sufficient confidence does the pipeline fall back to an AI-assisted
/// hypothesis (<see cref="Enums.MetricClassification.AiInterpreted"/>), which always carries lower confidence.
/// </summary>
public sealed record RootCause
{
    public required Guid Id { get; init; }
    public required Guid PatternId { get; init; }
    public required string CauseDescription { get; init; }
    public required MetricClassification Classification { get; init; }
    public required Confidence Confidence { get; init; }
    public required EngineVersion EngineVersion { get; init; }
}
