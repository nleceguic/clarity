using Clarity.Contracts.Champions;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

[ApiController]
[Route("api/v1/champions")]
public sealed class ChampionsController(
    IChampionRecommendationRepository championRecommendationRepository,
    IChampionProfileRepository championProfileRepository,
    IPatternRepository patternRepository) : ClarityControllerBase
{
    /// <summary>
    /// Serves whatever is already persisted — Phase 13's Fit Score/bucketer engines are fully built
    /// and tested, but nothing computes real <c>ChampionRecommendation</c> rows yet (that needs a
    /// per-match kill/objective/CS/gold aggregation pipeline this phase's scope doesn't cover — see
    /// the completion report's gap notes), so this list is honestly empty until a future phase wires
    /// real generation, rather than fabricating recommendations from data that doesn't exist.
    /// </summary>
    [HttpGet("recommendations")]
    public async Task<IActionResult> GetRecommendations(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return UnauthorizedPlaceholder();
        }

        var playerProfileId = await patternRepository.GetPlayerProfileIdAsync(playerId, cancellationToken);
        if (playerProfileId is null)
        {
            return Ok(Array.Empty<ChampionRecommendationResponse>());
        }

        var recommendations = await championRecommendationRepository.GetByPlayerProfileIdAsync(playerProfileId.Value, cancellationToken);
        var response = new List<ChampionRecommendationResponse>();
        foreach (var recommendation in recommendations)
        {
            var champion = await championProfileRepository.GetByIdAsync(recommendation.ChampionProfileId, cancellationToken);
            response.Add(new ChampionRecommendationResponse(
                champion?.ChampionId ?? 0,
                champion?.ChampionName ?? "Unknown",
                recommendation.Bucket.ToString(),
                recommendation.FitScore,
                1.0m,
                recommendation.MetaStrengthScore,
                1.0m,
                recommendation.Reason,
                recommendation.GeneratedAtUtc));
        }

        return Ok(response);
    }
}
