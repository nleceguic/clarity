using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Prevention.Models;

/// <summary>One deterministic rule's verdict from <see cref="RootCauseRuleLibrary"/> — the full Symptom→Pattern→Cause→RootCause chain (Spec §17.1), keyed by <see cref="Code"/> for <see cref="PreventionRuleGenerator"/> to key its templates on.</summary>
public sealed record RootCauseRuleMatch
{
    public required string Code { get; init; }

    /// <summary>The intermediate "Cause" level (Spec §17.1: "doesn't evaluate wave state before committing") — not persisted (<see cref="Domain.Entities.RootCause"/> has one description field, matching the "RootCause" the entity is named for), available for display/testing.</summary>
    public required string Cause { get; init; }

    /// <summary>The deepest "Root cause" level (Spec §17.1: "prioritizes immediate action over map-state check") — this is what gets persisted into <see cref="Domain.Entities.RootCause.CauseDescription"/>.</summary>
    public required string RootCause { get; init; }

    public required Confidence Confidence { get; init; }
}

/// <summary>Output of <see cref="IAiCausalHypothesisProvider"/> — never asserts a cause without explicitly saying whether one is even available (Principle 3: never silently omit).</summary>
public sealed record AiCausalHypothesisResult
{
    public required bool IsAvailable { get; init; }
    public string? CauseDescription { get; init; }
    public required Confidence Confidence { get; init; }
}

/// <summary>
/// Final output of <see cref="IRootCauseEngine"/> — always populated, in one of three states, matching
/// Spec §17.1's three-tier resolution order: a rule matched (<see cref="MetricClassification.Inferred"/>),
/// an AI hypothesis was available (<see cref="MetricClassification.AiInterpreted"/>, Phase 15's job to
/// ever actually produce), or neither (<see cref="MetricClassification.Unavailable"/> — explicit and
/// low-confidence, never silently omitted, per this phase's explicit testing requirement).
/// </summary>
public sealed record RootCauseResult
{
    public required string CauseDescription { get; init; }
    public string? IntermediateCause { get; init; }
    public required MetricClassification Classification { get; init; }
    public required Confidence Confidence { get; init; }

    /// <summary>The matched rule's <see cref="RootCauseRuleMatch.Code"/> when <see cref="Classification"/> is <see cref="MetricClassification.Inferred"/> — null otherwise (an AI hypothesis or an unavailable result has no <see cref="PreventionRuleGenerator"/> template to key on).</summary>
    public string? RuleCode { get; init; }
}
