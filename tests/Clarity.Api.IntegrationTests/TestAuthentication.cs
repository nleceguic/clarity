using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Clarity.Api.IntegrationTests;

/// <summary>
/// Every controller test in this project builds its controller by direct instantiation rather than
/// through a real HTTP request (see the Phase 5 plan's "Design decision" note), so the real
/// JwtBearer middleware never runs. This mirrors exactly what that middleware would have populated
/// on <c>HttpContext.User</c> from a valid token's `sub` claim, so
/// <see cref="Clarity.Api.Controllers.ClarityControllerBase.TryGetCallerPlayerId"/> behaves
/// identically to a real authenticated request.
/// </summary>
public static class TestAuthentication
{
    public static void SetCallerPlayerId(HttpContext httpContext, Guid playerId)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, playerId.ToString())], "TestAuth");
        httpContext.User = new ClaimsPrincipal(identity);
    }

    public static void ClearCallerPlayerId(HttpContext httpContext)
    {
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
    }
}
