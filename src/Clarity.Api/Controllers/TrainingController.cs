using Clarity.Api.Mapping;
using Clarity.Contracts.Training;
using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

[ApiController]
[Route("api/v1/training")]
public sealed class TrainingController(
    ITrainingGoalRepository trainingGoalRepository,
    IPreventionRuleRepository preventionRuleRepository,
    IPatternRepository patternRepository) : ClarityControllerBase
{
    [HttpGet("current")]
    public async Task<IActionResult> GetCurrent(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var goals = await trainingGoalRepository.GetByPlayerIdAsync(playerId, cancellationToken);
        var response = new List<TrainingGoalResponse>();
        foreach (var goal in goals.Where(g => !g.IsAchieved))
        {
            response.Add(await TrainingGoalMapper.ToResponseAsync(goal, preventionRuleRepository, patternRepository, cancellationToken));
        }

        return Ok(response);
    }

    /// <summary>Adopts an already-generated <see cref="Clarity.Domain.Entities.PreventionRule"/> as an active <see cref="TrainingGoal"/> (Spec §17.2: Clarity proposes the rule, the player commits to it as a goal).</summary>
    [HttpPost("goals")]
    public async Task<IActionResult> CreateGoal([FromBody] CreateTrainingGoalRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var rule = await preventionRuleRepository.GetByIdAsync(request.PreventionRuleId, cancellationToken);
        if (rule is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Prevention rule not found",
                detail: $"No prevention rule found with id '{request.PreventionRuleId}'.");
        }

        var pattern = await patternRepository.GetByIdAsync(rule.PatternId, cancellationToken);
        if (pattern is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Pattern not found",
                detail: "The prevention rule's originating pattern no longer exists.");
        }

        var playerProfileId = await patternRepository.GetPlayerProfileIdAsync(playerId, cancellationToken);
        if (playerProfileId is null || pattern.PlayerProfileId != playerProfileId.Value)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not your prevention rule",
                detail: "This prevention rule targets a different player's pattern.");
        }

        var (description, targetMetricDescription) = SplitRuleDescription(rule.Description);
        var goal = new TrainingGoal
        {
            Id = Guid.NewGuid(),
            PlayerId = playerId,
            PreventionRuleId = rule.Id,
            Description = description,
            TargetMetricDescription = targetMetricDescription,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };

        await trainingGoalRepository.AddAsync(goal, cancellationToken);

        var response = await TrainingGoalMapper.ToResponseAsync(goal, preventionRuleRepository, patternRepository, cancellationToken);
        return CreatedAtAction(nameof(GetCurrent), null, response);
    }

    /// <summary><see cref="Clarity.Analysis.Prevention.PreventionRuleGenerator"/>'s templates (Spec §17.2) end with a "Goal: ..." line ("Objetivo: ..." in the Spanish templates) — used as the structured target-metric description when present, falling back to the full rule text otherwise.</summary>
    private static (string Description, string TargetMetricDescription) SplitRuleDescription(string ruleDescription)
    {
        var goalLine = ruleDescription
            .Split('\n')
            .LastOrDefault(line => line.StartsWith("Goal:", StringComparison.Ordinal) || line.StartsWith("Objetivo:", StringComparison.Ordinal));

        return (ruleDescription, goalLine ?? ruleDescription);
    }
}
