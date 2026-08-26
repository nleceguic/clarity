namespace Clarity.Domain.Entities;

/// <summary>
/// One AI Coach question/answer exchange (Spec §19, Phase 15 step 6) — audit trail and future
/// eval-dataset growth. <see cref="CitedInsightIds"/> is a flat list of every structured-context item
/// id (Pattern/Strength/DecisionPoint/Insight/TrainingGoal — Spec §19.2's "specific Insight/Pattern/
/// Decision ID") the model actually cited in <see cref="Response"/>, named to match this phase's own
/// spec wording even though it is broader than literal <see cref="Insight"/> ids.
/// </summary>
public sealed record AiCoachInteraction
{
    public required Guid Id { get; init; }
    public required Guid PlayerId { get; init; }
    public required string Question { get; init; }
    public required string Response { get; init; }
    public required IReadOnlyList<Guid> CitedInsightIds { get; init; }
    public required bool GuardrailFallbackUsed { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
}
