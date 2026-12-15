using System.Text.Json;
using Clarity.Api.Middleware;
using Clarity.Ingestion.AccountLinking;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Clarity.Api.IntegrationTests.Middleware;

/// <summary>
/// Verifies <see cref="ExceptionHandlingMiddleware"/>'s exception-to-status mapping directly —
/// doesn't need Postgres/Testcontainers at all, since the middleware only inspects the exception
/// thrown by the next delegate and writes a response.
/// </summary>
public sealed class ExceptionHandlingMiddlewareTests
{
    private static async Task<(int StatusCode, ProblemDetails? Body, string? RetryAfter)> InvokeAsync(Exception exception)
    {
        var middleware = new ExceptionHandlingMiddleware(_ => throw exception, NullLogger<ExceptionHandlingMiddleware>.Instance);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var body = await JsonSerializer.DeserializeAsync<ProblemDetails>(context.Response.Body);
        var retryAfter = context.Response.Headers.RetryAfter.FirstOrDefault();

        return (context.Response.StatusCode, body, retryAfter);
    }

    [Fact]
    public async Task AccountNotFoundException_MapsTo404()
    {
        var (statusCode, body, _) = await InvokeAsync(new AccountNotFoundException("Faded Sky", "EUW"));

        Assert.Equal(StatusCodes.Status404NotFound, statusCode);
        Assert.Equal(StatusCodes.Status404NotFound, body!.Status);
    }

    [Fact]
    public async Task AccountAlreadyLinkedException_MapsTo409()
    {
        var (statusCode, _, _) = await InvokeAsync(new AccountAlreadyLinkedException("puuid", Guid.NewGuid()));

        Assert.Equal(StatusCodes.Status409Conflict, statusCode);
    }

    [Fact]
    public async Task UnsupportedRegionException_MapsTo400()
    {
        var (statusCode, _, _) = await InvokeAsync(new UnsupportedRegionException("na1"));

        Assert.Equal(StatusCodes.Status400BadRequest, statusCode);
    }

    [Fact]
    public async Task RiotApiRateLimitedException_MapsTo503WithRetryAfterHeader()
    {
        var (statusCode, _, retryAfter) = await InvokeAsync(new RiotApiRateLimitedException(TimeSpan.FromSeconds(30)));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, statusCode);
        Assert.Equal("30", retryAfter);
    }

    [Fact]
    public async Task RiotApiUnexpectedResponseException_MapsTo502()
    {
        var (statusCode, _, _) = await InvokeAsync(new RiotApiUnexpectedResponseException("unexpected shape"));

        Assert.Equal(StatusCodes.Status502BadGateway, statusCode);
    }

    [Theory]
    [InlineData(System.Net.HttpStatusCode.Unauthorized)]
    [InlineData(System.Net.HttpStatusCode.Forbidden)]
    public async Task RiotApiUnexpectedStatusException_KeyRejected_MapsTo503AsAConfigurationProblem(System.Net.HttpStatusCode riotStatus)
    {
        var (statusCode, body, _) = await InvokeAsync(new RiotApiUnexpectedStatusException(riotStatus, new Uri("https://europe.api.riotgames.com/x")));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, statusCode);
        Assert.Equal("The server's Riot API key was rejected", body!.Title);
    }

    [Fact]
    public async Task RiotApiUnexpectedStatusException_OtherStatus_MapsTo502()
    {
        var (statusCode, _, _) = await InvokeAsync(
            new RiotApiUnexpectedStatusException(System.Net.HttpStatusCode.InternalServerError, new Uri("https://europe.api.riotgames.com/x")));

        Assert.Equal(StatusCodes.Status502BadGateway, statusCode);
    }

    [Fact]
    public async Task MatchIngestionException_MapsTo502()
    {
        var (statusCode, _, _) = await InvokeAsync(new MatchIngestionException("could not parse match list"));

        Assert.Equal(StatusCodes.Status502BadGateway, statusCode);
    }

    [Fact]
    public async Task RateLimiterQueueFullException_MapsTo503()
    {
        var (statusCode, _, _) = await InvokeAsync(new RateLimiterQueueFullException(50));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, statusCode);
    }

    [Fact]
    public async Task UnknownException_MapsTo500()
    {
        var (statusCode, _, _) = await InvokeAsync(new InvalidOperationException("something no controller expected"));

        Assert.Equal(StatusCodes.Status500InternalServerError, statusCode);
    }
}
