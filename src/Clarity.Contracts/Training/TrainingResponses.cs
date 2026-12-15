namespace Clarity.Contracts.Training;

public sealed record PreventionRuleResponse(Guid Id, string Description, bool IsActive, DateTimeOffset CreatedAtUtc);

/// <summary>GET /api/v1/training/current and GET /api/v1/player/progress share this shape — a training goal plus the current live snapshot of the pattern it targets, when one is available.</summary>
public sealed record TrainingGoalResponse(
    Guid Id,
    string Description,
    string TargetMetricDescription,
    bool IsAchieved,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? AchievedAtUtc,
    PatternSnapshotResponse? CurrentPatternSnapshot);

public sealed record PatternSnapshotResponse(string TaxonomyCode, string Trend, decimal Impact, decimal? Confidence, int Occurrences);

/// <summary>POST /api/v1/training/goals — adopts an existing, already-generated <see cref="Clarity.Domain.Entities.PreventionRule"/> as an active goal (Spec §17.2's "Clarity proposes, the player commits").</summary>
public sealed record CreateTrainingGoalRequest(Guid PreventionRuleId);
