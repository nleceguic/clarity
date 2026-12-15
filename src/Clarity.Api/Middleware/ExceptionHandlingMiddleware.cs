using Clarity.Ingestion.AccountLinking;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Middleware;

/// <summary>
/// Global safety net (Spec §20, Phase 14 step 4) mapping every known domain/infrastructure exception
/// to an RFC 7807 <see cref="ProblemDetails"/> response with the correct status code. This is
/// defense-in-depth, not the primary error path: expected outcomes (not-found, ownership violations,
/// insufficient data) are handled by each controller returning the right <see cref="IActionResult"/>
/// directly — see the completion report's "ambiguity resolved" notes for why. This middleware exists
/// for genuinely exceptional upstream/infrastructure failures (Riot rate-limiting, unparseable
/// upstream responses, an unhandled bug) that legitimately propagate as exceptions, most reachable
/// today from <c>POST /api/v1/accounts/{id}/ingest</c>.
/// </summary>
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            var (statusCode, title, retryAfter, detail) = Map(exception);
            logger.LogError(exception, "Request failed with an unhandled exception, mapped to HTTP {StatusCode}.", statusCode);

            if (retryAfter is { } value)
            {
                context.Response.Headers.RetryAfter = ((int)value.TotalSeconds).ToString();
            }

            context.Response.ContentType = "application/problem+json";
            context.Response.StatusCode = statusCode;

            var problemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Type = $"https://httpstatuses.com/{statusCode}",
            };

            await context.Response.WriteAsJsonAsync(problemDetails);
        }
    }

    /// <summary>Internal (not private) so <c>ExceptionHandlingMiddlewareTests</c> can verify every mapping directly, without needing a live HTTP pipeline.</summary>
    internal static (int StatusCode, string Title, TimeSpan? RetryAfter, string Detail) Map(Exception exception) => exception switch
    {
        AccountNotFoundException => (StatusCodes.Status404NotFound, "Account not found", null, exception.Message),
        AccountAlreadyLinkedException => (StatusCodes.Status409Conflict, "Account already linked to a different player", null, exception.Message),
        UnsupportedRegionException => (StatusCodes.Status400BadRequest, "Unsupported region", null, exception.Message),
        RiotApiRateLimitedException riotRateLimited => (StatusCodes.Status503ServiceUnavailable, "The Riot API is rate-limited", riotRateLimited.RetryAfter, exception.Message),
        RiotApiUnexpectedResponseException => (StatusCodes.Status502BadGateway, "The Riot API returned an unexpected response", null, exception.Message),
        RiotApiUnexpectedStatusException { IsApiKeyRejected: true } => (StatusCodes.Status503ServiceUnavailable, "The server's Riot API key was rejected", null, "Riot rejected the server's API key. This is a server configuration problem."),
        RiotApiUnexpectedStatusException => (StatusCodes.Status502BadGateway, "The Riot API returned an unexpected response", null, exception.Message),
        MatchIngestionException => (StatusCodes.Status502BadGateway, "Match ingestion failed", null, exception.Message),
        RateLimiterQueueFullException => (StatusCodes.Status503ServiceUnavailable, "Too many requests are already queued for the upstream rate limiter", null, exception.Message),
        // Deliberately NOT exception.Message here — an unclassified exception (e.g. an Npgsql
        // connection failure) can embed the DB connection string/password; every *expected*
        // exception type above already carries a safe, developer-authored message instead.
        _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred", null, "An unexpected error occurred. Contact support if this persists."),
    };
}
