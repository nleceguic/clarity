using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clarity.AiCoach.Anthropic.Models;
using Microsoft.Extensions.Options;

namespace Clarity.AiCoach.Anthropic;

/// <summary>
/// Two independent retry mechanisms exist around an Anthropic call, and they must never be
/// confused with each other:
/// - THIS class's infrastructure retry: one retry, only for transient failures (network error,
///   client-side timeout, HTTP 429, HTTP 5xx). A non-transient failure (4xx other than 429 — a bad
///   request, an auth failure, etc.) is never retried, since retrying it would just reproduce the
///   same failure.
/// - <c>CoachService</c>'s guardrail retry: one retry, only when a fully successful HTTP response's
///   CONTENT fails <see cref="Guardrails.ClaimVerifier"/> (a hallucinated or uncited citation) —
///   entirely orthogonal to whether the HTTP call itself succeeded.
/// A single logical "ask the Coach a question" can therefore make up to 2 (guardrail) × 2 (infra) =
/// 4 real HTTP calls in the worst case — accepted deliberately for now, since the endpoint stays
/// synchronous with the existing ~30s per-call timeout rather than moving to an async/polling model.
/// </summary>
public sealed class AnthropicClient(IHttpClientFactory httpClientFactory, IOptions<AnthropicOptions> options) : IAnthropicClient
{
    public const string HttpClientName = "Anthropic";

    /// <summary>1 original attempt + 1 infrastructure retry, and no more.</summary>
    public const int MaxAttempts = 2;

    /// <summary>Backoff before the infra retry for a transient failure that carried no Retry-After hint (a 5xx, a timeout, a network error).</summary>
    public static readonly TimeSpan DefaultTransientRetryDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>Upper bound on how long the infra retry will wait even when the provider's own Retry-After header asks for longer — keeps one retry from single-handedly blowing the synchronous request budget.</summary>
    public static readonly TimeSpan MaxRateLimitRetryDelay = TimeSpan.FromSeconds(5);

    private readonly AnthropicOptions _options = options.Value;

    public async Task<AnthropicResult> SendMessageAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var (result, isTransient) = await SendOnceAsync(systemPrompt, userMessage, cancellationToken);

            if (!isTransient || attempt == MaxAttempts)
            {
                return result;
            }

            var delay = result is AnthropicResult.RateLimited { RetryAfter: { } retryAfter }
                ? (retryAfter < MaxRateLimitRetryDelay ? retryAfter : MaxRateLimitRetryDelay)
                : DefaultTransientRetryDelay;
            await Task.Delay(delay, cancellationToken);
        }

        // Unreachable — the loop above always returns by MaxAttempts.
        throw new InvalidOperationException($"{nameof(AnthropicClient)}.{nameof(SendMessageAsync)} exited its attempt loop without returning.");
    }

    /// <summary>One HTTP attempt. <c>IsTransient</c> tells the caller whether this specific failure is worth retrying — irrelevant for a <see cref="AnthropicResult.Success"/>.</summary>
    private async Task<(AnthropicResult Result, bool IsTransient)> SendOnceAsync(
        string systemPrompt, string userMessage, CancellationToken cancellationToken)
    {
        var httpClient = httpClientFactory.CreateClient(HttpClientName);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{AnthropicOptions.BaseUrl}/v1/messages")
        {
            Content = JsonContent.Create(
                new AnthropicMessageRequest
                {
                    Model = _options.Model,
                    MaxTokens = _options.MaxTokens,
                    System = systemPrompt,
                    Messages = [new AnthropicMessage { Role = "user", Content = userMessage }],
                },
                options: AnthropicJsonOptions.Default),
        };
        request.Headers.TryAddWithoutValidation("x-api-key", _options.ApiKey);
        request.Headers.TryAddWithoutValidation("anthropic-version", AnthropicOptions.ApiVersion);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // The caller's own cancellationToken firing is a genuine cancellation, not a provider
            // failure — only a client-side timeout (TaskCanceledException with the caller's token
            // still unset) or a transport-level failure counts as "the provider call failed", and
            // both are transient (network blip / momentary slowness), so worth the infra retry.
            return (new AnthropicResult.Unavailable($"Request to the Anthropic API failed: {ex.Message}"), IsTransient: true);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return (new AnthropicResult.RateLimited(response.Headers.RetryAfter?.Delta), IsTransient: true);
            }

            if (!response.IsSuccessStatusCode)
            {
                var reason = await TryReadErrorMessageAsync(response, cancellationToken);
                var unavailable = new AnthropicResult.Unavailable(reason ?? $"Anthropic API returned {(int)response.StatusCode} {response.StatusCode}.");
                // 5xx is the provider's own infrastructure failing — transient, worth retrying.
                // Any other 4xx (400 bad request, 401/403 auth, 404, ...) will fail identically on
                // a retry, so it is never retried.
                return (unavailable, IsTransient: (int)response.StatusCode >= 500);
            }

            AnthropicMessageResponse? body;
            try
            {
                body = await response.Content.ReadFromJsonAsync<AnthropicMessageResponse>(AnthropicJsonOptions.Default, cancellationToken);
            }
            catch (JsonException ex)
            {
                // A malformed body on an HTTP 200 is a contract/data problem, not an infra
                // problem — retrying would very likely reproduce the same malformed response.
                return (new AnthropicResult.Unavailable($"Could not parse the Anthropic API response: {ex.Message}"), IsTransient: false);
            }

            var text = body?.Content?
                .Where(block => block.Type == "text" && block.Text is not null)
                .Select(block => block.Text!)
                .ToList();

            if (text is null or { Count: 0 })
            {
                return (new AnthropicResult.Unavailable("Anthropic API response contained no text content."), IsTransient: false);
            }

            return (new AnthropicResult.Success(string.Join("\n", text)), IsTransient: false);
        }
    }

    private static async Task<string?> TryReadErrorMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var errorBody = await response.Content.ReadFromJsonAsync<AnthropicErrorResponse>(AnthropicJsonOptions.Default, cancellationToken);
            return errorBody?.Error?.Message;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
