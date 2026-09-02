using Clarity.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

[ApiController]
[Route("api/v1/analysis")]
public sealed class AnalysisController(
    IPlayerAnalysisRunner analysisRunner,
    IPlayerProfileCalculator playerProfileCalculator,
    IChampionRecommendationCalculator championRecommendationCalculator,
    IAnalysisRunStore analysisRunStore) : ClarityControllerBase
{
    [HttpPost("run")]
    public async Task<IActionResult> Run(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var locale = GetLocale();

        // Patterns are gated on an existing PlayerProfile row — recompute it first so a caller who
        // has analyzed matches but no profile yet (e.g. never triggered ingest's own auto-recompute)
        // isn't stuck on "no player profile exists yet" forever.
        await playerProfileCalculator.RecomputeAsync(playerId, cancellationToken);

        var response = await analysisRunner.RunAsync(playerId, locale, cancellationToken);
        await championRecommendationCalculator.RecomputeAsync(playerId, locale, cancellationToken);
        return Ok(response);
    }

    [HttpGet("{id:guid}")]
    public IActionResult Get(Guid id)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var record = analysisRunStore.Get(id);
        if (record is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Analysis run not found",
                detail: $"No analysis run found with id '{id}' (runs are tracked in-memory for this process's lifetime only — see AnalysisRunResponse's doc comment).");
        }

        if (record.PlayerId != playerId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not your analysis run",
                detail: "This analysis run belongs to a different player.");
        }

        return Ok(record.Response);
    }
}
