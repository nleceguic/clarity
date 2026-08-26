using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions.Models;

/// <summary>
/// One candidate decision point found by a detector (Spec §14) — ground-truth facts about what
/// happened, not yet scored or classified. <see cref="Decisions.IDecisionScorer"/> turns this into a
/// <see cref="DecisionScoreResult"/>.
/// </summary>
public sealed record DetectedDecisionPoint
{
    public required DecisionPointType Type { get; init; }
    public required long TimestampMs { get; init; }
    public required string ActionDescription { get; init; }
    public int? RelatedEnemyParticipantId { get; init; }
    public string? MonsterType { get; init; }
    public IReadOnlyDictionary<string, object?>? Details { get; init; }
}
