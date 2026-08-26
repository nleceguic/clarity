using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Decisions.Models;

/// <summary>
/// A rule-derived candidate action the player could have taken instead (Spec §14.2) — mirrors
/// <see cref="Clarity.Domain.Entities.Alternative"/> minus identity/FK fields, produced by
/// <see cref="Decisions.AlternativeRuleLibrary"/>. Never generated via an AI/LLM call — deterministic
/// per the architecture (Spec §10.1, Principle 4).
/// </summary>
public sealed record ScoredAlternative
{
    public required string Description { get; init; }
    public required decimal CounterfactualValue { get; init; }
    public required Confidence Confidence { get; init; }
}
