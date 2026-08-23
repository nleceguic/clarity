namespace Clarity.Domain.Entities;

/// <summary>
/// A generated, checklist-style rule tied to the exact <see cref="Pattern"/> that spawned it
/// (Spec §17.2). Mutable: automatically proposed for retirement once the underlying pattern's
/// trend turns <see cref="PatternTrend.Decreasing"/> for a sustained window. 0—1 active <see cref="TrainingGoal"/>.
/// </summary>
public sealed class PreventionRule
{
    public required Guid Id { get; init; }
    public required Guid PatternId { get; init; }
    public required string Description { get; init; }
    public bool IsActive { get; set; } = true;
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset? RetiredAtUtc { get; set; }
    public Guid? ActiveTrainingGoalId { get; set; }
}
