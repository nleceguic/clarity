using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

/// <summary>
/// Shared placeholder-auth (Phase 5) helper every Phase 14 controller uses. Reads the required
/// X-Player-Id header instead of validating a real credential — NOT production-safe (anyone can
/// claim to be any player by setting this header themselves), replaced by JWT-based authentication
/// in Phase 18, at which point every controller inheriting this must be revisited.
/// </summary>
public abstract class ClarityControllerBase : ControllerBase
{
    protected const string PlayerIdHeaderName = "X-Player-Id";

    protected bool TryGetCallerPlayerId(out Guid playerId)
    {
        if (Request.Headers.TryGetValue(PlayerIdHeaderName, out var header) && Guid.TryParse(header, out playerId))
        {
            return true;
        }

        playerId = Guid.Empty;
        return false;
    }

    protected IActionResult UnauthorizedPlaceholder() =>
        Unauthorized(new { message = $"{PlayerIdHeaderName} header is required (placeholder auth, Phase 18 replaces this)." });
}
