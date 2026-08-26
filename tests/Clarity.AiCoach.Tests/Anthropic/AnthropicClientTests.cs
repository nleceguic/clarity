using System.Net;
using Clarity.AiCoach.Anthropic;
using Clarity.AiCoach.Tests.Fakes;
using Microsoft.Extensions.Options;
using Xunit;

namespace Clarity.AiCoach.Tests.Anthropic;

public sealed class AnthropicClientTests
{
    private const string TestApiKey = "TEST-ANTHROPIC-KEY-PLACEHOLDER-DO-NOT-LOG";

    private static AnthropicClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new FixtureHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var factory = new SingleClientHttpClientFactory(httpClient);
        var options = Options.Create(new AnthropicOptions { ApiKey = TestApiKey, Model = "claude-sonnet-5", MaxTokens = 512, TimeoutSeconds = 30 });
        return new AnthropicClient(factory, options);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task SendMessageAsync_Success_ReturnsTextAndSendsCorrectHeaders()
    {
        HttpRequestMessage? capturedRequest = null;
        var client = CreateClient(request =>
        {
            capturedRequest = request;
            return JsonResponse(HttpStatusCode.OK, """{"id":"msg_1","type":"message","role":"assistant","content":[{"type":"text","text":"Hello, coach here."}],"model":"claude-sonnet-5","stop_reason":"end_turn"}""");
        });

        var result = await client.SendMessageAsync("system prompt", "user message");

        var success = Assert.IsType<AnthropicResult.Success>(result);
        Assert.Equal("Hello, coach here.", success.Text);

        Assert.NotNull(capturedRequest);
        Assert.Equal(TestApiKey, capturedRequest!.Headers.GetValues("x-api-key").Single());
        Assert.Equal(AnthropicOptions.ApiVersion, capturedRequest.Headers.GetValues("anthropic-version").Single());
        Assert.Equal("https://api.anthropic.com/v1/messages", capturedRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task SendMessageAsync_ConcatenatesMultipleTextBlocks()
    {
        var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK,
            """{"content":[{"type":"text","text":"First."},{"type":"text","text":"Second."}]}"""));

        var result = await client.SendMessageAsync("system", "user");

        var success = Assert.IsType<AnthropicResult.Success>(result);
        Assert.Equal("First.\nSecond.", success.Text);
    }

    [Fact]
    public async Task SendMessageAsync_ServerErrorOnBothAttempts_RetriesOnceThenReturnsUnavailable()
    {
        var callCount = 0;
        var client = CreateClient(_ =>
        {
            callCount++;
            return JsonResponse(HttpStatusCode.InternalServerError,
                """{"type":"error","error":{"type":"api_error","message":"Something went wrong upstream."}}""");
        });

        var result = await client.SendMessageAsync("system", "user");

        var unavailable = Assert.IsType<AnthropicResult.Unavailable>(result);
        Assert.Equal("Something went wrong upstream.", unavailable.Reason);
        Assert.Equal(AnthropicClient.MaxAttempts, callCount);
    }

    [Fact]
    public async Task SendMessageAsync_ServerErrorThenSuccess_InfraRetryRecovers()
    {
        var callCount = 0;
        var client = CreateClient(_ =>
        {
            callCount++;
            return callCount == 1
                ? JsonResponse(HttpStatusCode.InternalServerError, """{"error":{"message":"transient"}}""")
                : JsonResponse(HttpStatusCode.OK, """{"content":[{"type":"text","text":"Recovered."}]}""");
        });

        var result = await client.SendMessageAsync("system", "user");

        var success = Assert.IsType<AnthropicResult.Success>(result);
        Assert.Equal("Recovered.", success.Text);
        Assert.Equal(2, callCount);
    }

    [Fact]
    public async Task SendMessageAsync_RateLimitedOnBothAttempts_RetriesOnceThenReturnsRateLimited()
    {
        var callCount = 0;
        var client = CreateClient(_ =>
        {
            callCount++;
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMilliseconds(10));
            return response;
        });

        var result = await client.SendMessageAsync("system", "user");

        var rateLimited = Assert.IsType<AnthropicResult.RateLimited>(result);
        Assert.Equal(TimeSpan.FromMilliseconds(10), rateLimited.RetryAfter);
        Assert.Equal(AnthropicClient.MaxAttempts, callCount);
    }

    [Fact]
    public async Task SendMessageAsync_RateLimitedThenSuccess_InfraRetryRecovers()
    {
        var callCount = 0;
        var client = CreateClient(_ =>
        {
            callCount++;
            if (callCount == 1)
            {
                var rateLimited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                rateLimited.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMilliseconds(10));
                return rateLimited;
            }

            return JsonResponse(HttpStatusCode.OK, """{"content":[{"type":"text","text":"Recovered."}]}""");
        });

        var result = await client.SendMessageAsync("system", "user");

        Assert.IsType<AnthropicResult.Success>(result);
        Assert.Equal(2, callCount);
    }

    [Fact]
    public async Task SendMessageAsync_BadRequest_NonTransient_DoesNotRetry()
    {
        var callCount = 0;
        var client = CreateClient(_ =>
        {
            callCount++;
            return JsonResponse(HttpStatusCode.BadRequest, """{"type":"error","error":{"type":"invalid_request_error","message":"model field is required"}}""");
        });

        var result = await client.SendMessageAsync("system", "user");

        var unavailable = Assert.IsType<AnthropicResult.Unavailable>(result);
        Assert.Equal("model field is required", unavailable.Reason);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task SendMessageAsync_Unauthorized_NonTransient_DoesNotRetry()
    {
        var callCount = 0;
        var client = CreateClient(_ =>
        {
            callCount++;
            return JsonResponse(HttpStatusCode.Unauthorized, """{"type":"error","error":{"type":"authentication_error","message":"invalid x-api-key"}}""");
        });

        var result = await client.SendMessageAsync("system", "user");

        Assert.IsType<AnthropicResult.Unavailable>(result);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task SendMessageAsync_TransportFailureOnBothAttempts_RetriesOnceThenReturnsUnavailable()
    {
        var callCount = 0;
        var client = CreateClient(_ =>
        {
            callCount++;
            throw new HttpRequestException("connection refused");
        });

        var result = await client.SendMessageAsync("system", "user");

        var unavailable = Assert.IsType<AnthropicResult.Unavailable>(result);
        Assert.Contains("connection refused", unavailable.Reason);
        Assert.Equal(AnthropicClient.MaxAttempts, callCount);
    }

    [Fact]
    public async Task SendMessageAsync_TransportFailureThenSuccess_InfraRetryRecovers()
    {
        var callCount = 0;
        var client = CreateClient(_ =>
        {
            callCount++;
            if (callCount == 1)
            {
                throw new HttpRequestException("connection refused");
            }

            return JsonResponse(HttpStatusCode.OK, """{"content":[{"type":"text","text":"Recovered."}]}""");
        });

        var result = await client.SendMessageAsync("system", "user");

        Assert.IsType<AnthropicResult.Success>(result);
        Assert.Equal(2, callCount);
    }

    [Fact]
    public async Task SendMessageAsync_ClientSideTimeoutOnBothAttempts_RetriesOnceThenReturnsUnavailable()
    {
        var callCount = 0;
        var client = CreateClient(_ =>
        {
            callCount++;
            throw new TaskCanceledException("The request timed out.");
        });

        var result = await client.SendMessageAsync("system", "user", CancellationToken.None);

        Assert.IsType<AnthropicResult.Unavailable>(result);
        Assert.Equal(AnthropicClient.MaxAttempts, callCount);
    }

    [Fact]
    public async Task SendMessageAsync_CallerCancelsExplicitly_PropagatesCancellation_DoesNotReturnUnavailable()
    {
        // FixtureHttpMessageHandler checks the token before ever invoking the responder (see its own
        // doc comment), so a pre-cancelled token never reaches the responder at all — there's nothing
        // to count calls against here. What matters is proven by ThrowsAnyAsync below: the exception
        // propagates directly out of SendMessageAsync rather than being caught and turned into a
        // (wrongly retried) AnthropicResult.
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var client = CreateClient(_ => throw new OperationCanceledException(cts.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.SendMessageAsync("system", "user", cts.Token));
    }

    [Fact]
    public async Task SendMessageAsync_EmptyContent_NonTransient_DoesNotRetry()
    {
        var callCount = 0;
        var client = CreateClient(_ =>
        {
            callCount++;
            return JsonResponse(HttpStatusCode.OK, """{"content":[]}""");
        });

        var result = await client.SendMessageAsync("system", "user");

        Assert.IsType<AnthropicResult.Unavailable>(result);
        Assert.Equal(1, callCount);
    }
}
