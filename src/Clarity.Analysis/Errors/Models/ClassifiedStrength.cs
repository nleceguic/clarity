using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Errors.Models;

/// <summary>
/// One positively-classified moment at a decision point (Spec §16, Principle 6) — mirrors
/// <see cref="Clarity.Domain.Entities.Strength"/> minus identity/FK fields, produced by
/// <see cref="IStrengthClassifier"/>. Held to the identical evidence/confidence rigor as
/// <see cref="ClassifiedError"/> — strengths are never a lightweight afterthought.
/// </summary>
public sealed record ClassifiedStrength
{
    public required string Category { get; init; }
    public required IReadOnlyList<Guid> EvidenceEventIds { get; init; }
    public required Confidence Confidence { get; init; }
}
