using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Errors.Models;

/// <summary>
/// One classified mistake at a decision point (Spec §15) — mirrors
/// <see cref="Clarity.Domain.Entities.Error"/> minus identity/FK fields, produced by
/// <see cref="IErrorClassifier"/>.
/// </summary>
public sealed record ClassifiedError
{
    public required ErrorTaxonomyCode TaxonomyCode { get; init; }
    public required string Severity { get; init; }
    public required IReadOnlyList<Guid> EvidenceEventIds { get; init; }
    public string? ProbableCause { get; init; }
    public required Confidence Confidence { get; init; }
}
