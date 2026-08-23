using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Domain.Entities;

/// <summary>
/// A classified mistake at a <see cref="DecisionPoint"/> (Spec §15). Every error record carries
/// its evidence (linked Timeline event IDs), a probable cause, and a confidence — never a bare label.
/// </summary>
public sealed record Error
{
    public required Guid Id { get; init; }
    public required Guid DecisionPointId { get; init; }
    public required ErrorTaxonomyCode TaxonomyCode { get; init; }
    public required string Severity { get; init; }
    public IReadOnlyList<Guid> EvidenceEventIds { get; init; } = [];
    public string? ProbableCause { get; init; }
    public required Confidence Confidence { get; init; }
    public required EngineVersion EngineVersion { get; init; }
}
