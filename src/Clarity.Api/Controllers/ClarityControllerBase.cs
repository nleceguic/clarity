using System.Security.Claims;
using Clarity.Api.Localization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

/// <summary>
/// Shared auth (Phase 18) every resource-scoped controller inherits: <see cref="AuthorizeAttribute"/>
/// rejects unauthenticated real HTTP requests before the action runs, and
/// <see cref="TryGetCallerPlayerId"/> reads the caller's id from the validated JWT's `sub` claim
/// (mapped to <see cref="ClaimTypes.NameIdentifier"/> by the default JWT inbound claim mapping) —
/// never from a client-supplied header. The manual check stays alongside <see cref="AuthorizeAttribute"/>
/// because most of this project's controller tests invoke actions directly against a real Postgres,
/// bypassing the ASP.NET Core authorization middleware entirely (see the Phase 5 plan's "Design
/// decision" note) — those tests set <c>HttpContext.User</c> directly and rely on this method.
/// </summary>
[Authorize]
public abstract class ClarityControllerBase : ControllerBase
{
    protected bool TryGetCallerPlayerId(out Guid playerId)
    {
        var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (claimValue is not null && Guid.TryParse(claimValue, out playerId))
        {
            return true;
        }

        playerId = Guid.Empty;
        return false;
    }

    protected IActionResult Unauthenticated() =>
        Unauthorized(new { message = Messages.ValidAccessTokenRequired(GetLocale()) });

    protected string GetLocale() => LocaleResolver.Resolve(Request);
}
