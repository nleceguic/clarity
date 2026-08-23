using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Domain.Entities;

/// <summary>
/// A detected moment of choice in a <see cref="Participant"/>'s timeline (Spec §14).
/// 1—1 <see cref="Decision"/>; 1—N <see cref="Alternative"/>; 0—N <see cref="Error"/>; 0—N <see cref="Strength"/>.
/// </summary>
public sealed record DecisionPoint
{
    public required Guid Id { get; init; }
    public required Guid ParticipantId { get; init; }
    public required int TimestampMs { get; init; }
    public required DecisionPointType Type { get; init; }
    public required Confidence ObservableScore { get; init; }
    public required Confidence TrueStateScore { get; init; }
    public required DecisionQuality Quality { get; init; }
    public required Confidence Confidence { get; init; }
    public required EngineVersion EngineVersion { get; init; }
}
