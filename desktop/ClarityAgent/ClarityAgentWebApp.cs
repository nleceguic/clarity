using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ClarityAgent;

/// <summary>
/// Builds the agent's local-only HTTP surface: GET /local-replays (the signal the frontend polls
/// to decide whether to show "View in Replay") and GET /launch-replay (the click handler, which
/// hands off to <see cref="IReplayLauncher"/> -- no file content ever crosses this boundary,
/// only match IDs and yes/no availability). Built as a standalone WebApplication rather than
/// being wired directly into <see cref="ClarityAgentTrayApp"/> so it can be started and hit with
/// real HTTP requests in tests without any WinForms/tray dependency.
/// </summary>
public static class ClarityAgentWebApp
{
    private static readonly string[] AllowedLocalOriginPrefixes = ["http://localhost:", "http://127.0.0.1:"];

    public static WebApplication Build(IReplayFileLocator locator, IReplayLauncher launcher, string url)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls(url);
        builder.Logging.ClearProviders();

        var app = builder.Build();

        app.Use(async (context, next) =>
        {
            ApplyCorsHeadersForLocalOrigin(context);
            if (HttpMethods.IsOptions(context.Request.Method))
            {
                context.Response.StatusCode = StatusCodes.Status204NoContent;
                return;
            }

            await next();
        });

        app.MapGet("/local-replays", (HttpContext context) =>
        {
            var matchIds = LocalReplayEndpoints.ParseMatchIds(context.Request.Query["matchIds"]);
            return Results.Json(LocalReplayEndpoints.BuildAvailabilityResponse(matchIds, locator));
        });

        app.MapGet("/launch-replay", (HttpContext context) =>
        {
            var matchId = context.Request.Query["matchId"].ToString();
            if (string.IsNullOrWhiteSpace(matchId))
            {
                return Results.BadRequest("matchId query parameter is required.");
            }

            if (!LocalReplayEndpoints.TryGetReplayPath(matchId, locator, out var filePath))
            {
                return Results.NotFound();
            }

            launcher.Launch(filePath!);
            return Results.Ok();
        });

        return app;
    }

    /// <summary>
    /// Reflects the request's Origin back only when it's a loopback address, so the frontend
    /// (running on the same machine) can read the response while an arbitrary remote site
    /// embedding a cross-origin request can't read it back through the browser.
    /// </summary>
    private static void ApplyCorsHeadersForLocalOrigin(HttpContext context)
    {
        var origin = context.Request.Headers.Origin.ToString();
        if (origin.Length == 0 || !AllowedLocalOriginPrefixes.Any(prefix => origin.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        context.Response.Headers.AccessControlAllowOrigin = origin;
        context.Response.Headers.AccessControlAllowMethods = "GET, OPTIONS";
    }
}
