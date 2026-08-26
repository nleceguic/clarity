using Clarity.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

[ApiController]
[Route("api/v1/analysis")]
public sealed class AnalysisController(IPlayerAnalysisRunner analysisRunner, IAnalysisRunStore analysisRunStore) : ClarityControllerBase
{
    [HttpPost("run")]
    public async Task<IActionResult> Run(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return UnauthorizedPlaceholder();
        }

        var response = await analysisRunner.RunAsync(playerId, cancellationToken);
        return Ok(response);
    }

    [HttpGet("{id:guid}")]
    public IActionResult Get(Guid id)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return UnauthorizedPlaceholder();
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
