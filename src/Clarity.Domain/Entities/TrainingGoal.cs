namespace Clarity.Domain.Entities;

/// <summary>
/// A player-accepted <see cref="PreventionRule"/>, tracked for progress across subsequent
/// matches (Spec §27 MVP item 6). Mutable: achievement status updates as new matches are analyzed.
/// </summary>
public sealed class TrainingGoal
{
    public required Guid Id { get; init; }
    public required Guid PlayerId { get; init; }
    public Guid? PreventionRuleId { get; init; }
    public required string Description { get; init; }
    public required string TargetMetricDescription { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public bool IsAchieved { get; set; }
    public DateTimeOffset? AchievedAtUtc { get; set; }
}
