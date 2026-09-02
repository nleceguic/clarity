using Clarity.AiCoach;
using Clarity.Api.Localization;
using Clarity.Contracts.Coach;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

/// <summary>Spec §19 — the real AI Coach, wired to <see cref="ICoachService"/> (Phase 15).</summary>
[ApiController]
[Route("api/v1/coach")]
public sealed class CoachController(ICoachService coachService) : ClarityControllerBase
{
    [HttpPost("ask")]
    public async Task<IActionResult> Ask([FromBody] AskCoachRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var locale = GetLocale();
        if (string.IsNullOrWhiteSpace(request.Question))
        {
            return BadRequest(new { message = Messages.QuestionRequired(locale) });
        }

        var result = await coachService.AskAsync(playerId, request.Question, request.MatchId, locale, cancellationToken);

        return result switch
        {
            CoachAnswerResult.Answered answered => Ok(new AskCoachResponse(
                answered.Response, answered.CitedIds, answered.GuardrailFallbackUsed, DateTimeOffset.UtcNow)),
            CoachAnswerResult.ProviderUnavailable unavailable => Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "AI provider unavailable",
                detail: unavailable.Reason),
            _ => throw new InvalidOperationException($"Unhandled {nameof(CoachAnswerResult)} case: {result.GetType().Name}."),
        };
    }
}
