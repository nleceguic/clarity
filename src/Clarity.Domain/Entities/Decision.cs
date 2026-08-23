namespace Clarity.Domain.Entities;

/// <summary>The action the player actually took at a <see cref="DecisionPoint"/> — a DETERMINISTIC fact (Spec §14.2).</summary>
public sealed record Decision
{
    public required Guid Id { get; init; }
    public required Guid DecisionPointId { get; init; }
    public required string ActionDescription { get; init; }
    public required int ActionTimestampMs { get; init; }
}
