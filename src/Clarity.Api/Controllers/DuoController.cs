using Clarity.Contracts.Common;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

/// <summary>Explicit 501 stub (Spec §28b: duo-queue analysis is a V1/post-MVP roadmap item, not implemented by this plan).</summary>
[ApiController]
[Route("api/v1/duo")]
public sealed class DuoController : ClarityControllerBase
{
    [HttpGet("{duoId:guid}/insights")]
    public IActionResult GetInsights(Guid duoId)
    {
        if (!TryGetCallerPlayerId(out _))
        {
            return UnauthorizedPlaceholder();
        }

        return StatusCode(StatusCodes.Status501NotImplemented, new NotImplementedResponse(
            "Duo-queue coordination analysis is planned for a future release and is not implemented in this MVP.",
            "V1 / post-MVP (Project Spec roadmap §28b)"));
    }
}
