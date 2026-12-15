using Clarity.Contracts.Training;
using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;

namespace Clarity.Api.Mapping;

/// <summary>Shared by <c>PlayerController</c> (GET /player/progress) and <c>TrainingController</c> (GET /training/current) — both surface the same shape.</summary>
internal static class TrainingGoalMapper
{
    public static async Task<TrainingGoalResponse> ToResponseAsync(
        TrainingGoal goal,
        IPreventionRuleRepository preventionRuleRepository,
        IPatternRepository patternRepository,
        CancellationToken cancellationToken)
    {
        PatternSnapshotResponse? snapshot = null;

        if (goal.PreventionRuleId is { } ruleId)
        {
            var rule = await preventionRuleRepository.GetByIdAsync(ruleId, cancellationToken);
            if (rule is not null)
            {
                var pattern = await patternRepository.GetByIdAsync(rule.PatternId, cancellationToken);
                if (pattern is not null)
                {
                    snapshot = new PatternSnapshotResponse(pattern.TaxonomyCode.ToString(), pattern.Trend.ToString(), pattern.Impact, pattern.Confidence, pattern.Occurrences);
                }
            }
        }

        return new TrainingGoalResponse(
            goal.Id, goal.Description, goal.TargetMetricDescription, goal.IsAchieved,
            goal.CreatedAtUtc, goal.AchievedAtUtc, snapshot);
    }
}
