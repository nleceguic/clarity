using Clarity.Domain.ValueObjects;

namespace Clarity.Domain.Entities;

/// <summary>
/// A positively-classified moment at a <see cref="DecisionPoint"/> — mirrors the Error Engine
/// pipeline so strengths are identified with the same rigor as weaknesses (Principle 6, Spec §16).
/// </summary>
public sealed record Strength
{
    public required Guid Id { get; init; }
    public required Guid DecisionPointId { get; init; }
    public required string Category { get; init; }
    public IReadOnlyList<Guid> EvidenceEventIds { get; init; } = [];
    public required Confidence Confidence { get; init; }
    public required EngineVersion EngineVersion { get; init; }
}
