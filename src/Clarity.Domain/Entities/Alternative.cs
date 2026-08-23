using Clarity.Domain.ValueObjects;

namespace Clarity.Domain.Entities;

/// <summary>
/// A rule-derived candidate action the player could have taken instead, with a scored
/// counterfactual value and its own confidence band (Spec §14.2 — never a bare number).
/// </summary>
public sealed record Alternative
{
    public required Guid Id { get; init; }
    public required Guid DecisionPointId { get; init; }
    public required string Description { get; init; }
    public required decimal CounterfactualValue { get; init; }
    public required Confidence Confidence { get; init; }
    public required EngineVersion EngineVersion { get; init; }
}
