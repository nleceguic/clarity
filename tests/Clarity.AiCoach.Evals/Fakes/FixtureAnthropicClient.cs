using Clarity.AiCoach.Anthropic;

namespace Clarity.AiCoach.Evals.Fakes;

/// <summary>
/// Deterministic offline stand-in for the real Anthropic API — used when no
/// <c>ANTHROPIC_API_KEY</c> is configured for this run (see <see cref="EvalRunner"/>'s doc comment).
/// Always returns the golden example's own hand-written <c>ExpectedGoodResponse</c>, so what gets
/// exercised for real is the actual <c>CoachService</c>/<c>ClaimVerifier</c> guardrail pipeline
/// against a known-correct answer shape — not the live model's behavior, which this mode cannot test.
/// </summary>
internal sealed class FixtureAnthropicClient(string response) : IAnthropicClient
{
    public int CallCount { get; private set; }

    public Task<AnthropicResult> SendMessageAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default)
    {
        CallCount++;
        return Task.FromResult<AnthropicResult>(new AnthropicResult.Success(response));
    }
}
