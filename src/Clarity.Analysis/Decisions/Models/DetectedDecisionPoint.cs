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

    /// <summary>
    /// How sure the detector is that this decision happened at all, separate from how well it was
    /// informed. 1.00 when a ground-truth event anchors it (e.g. a kill the observer took part in);
    /// lower when the detector inferred it from frame positions alone. Never feeds the scores or the
    /// quality level, only the confidence paired with them.
    /// </summary>
    public decimal DetectionConfidence { get; init; } = 1.00m;
}
