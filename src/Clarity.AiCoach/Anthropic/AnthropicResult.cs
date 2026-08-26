namespace Clarity.AiCoach.Anthropic;

/// <summary>
/// Outcome of one Anthropic Messages API call — mirrors <c>Clarity.Ingestion.RiotApi.RiotApiResult</c>'s
/// shape (Phase 4's established pattern): expected, non-exceptional outcomes are cases here, not
/// exceptions; genuinely unexpected failures still throw.
/// </summary>
public abstract record AnthropicResult
{
    private AnthropicResult()
    {
    }

    public sealed record Success(string Text) : AnthropicResult;

    /// <summary>Network failure, timeout, or a non-2xx/429 status — every reason the provider call itself couldn't be completed, collapsed into one case since callers (Spec's "LLM provider call fails/times out" -&gt; 503) treat them identically.</summary>
    public sealed record Unavailable(string Reason) : AnthropicResult;

    public sealed record RateLimited(TimeSpan? RetryAfter) : AnthropicResult;
}
