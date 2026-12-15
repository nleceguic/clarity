using Clarity.Api.Localization;
using Clarity.Api.Services;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

[ApiController]
[Route("api/v1/analysis")]
public sealed class AnalysisController(
    IAnalysisRunScheduler analysisRunScheduler,
    IAnalysisRunRepository analysisRunRepository) : ClarityControllerBase
{
    public static string RunLocation(Guid runId) => $"/api/v1/analysis/{runId}";

    /// <summary>
    /// Starts a Recompute run: no Riot calls, analyzes whatever is still pending for the caller's accounts
    /// and recomputes their profile, patterns and champion recommendations. Returns 202 with the run, or
    /// the caller's already active Recompute run.
    /// </summary>
    [HttpPost("run")]
    public async Task<IActionResult> Run(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var start = await analysisRunScheduler.StartRecomputeAsync(playerId, cancellationToken);
        return Accepted(RunLocation(start.Run.Id), AnalysisRunResponseMapper.ToResponse(start.Run, GetLocale()));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var run = await analysisRunRepository.GetByIdAsync(id, cancellationToken);
        if (run is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Analysis run not found", detail: Messages.AnalysisRunNotFound(GetLocale(), id));
        }

        if (run.PlayerId != playerId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not your analysis run", detail: Messages.NotYourAnalysisRun(GetLocale()));
        }

        return Ok(AnalysisRunResponseMapper.ToResponse(run, GetLocale()));
    }
}
