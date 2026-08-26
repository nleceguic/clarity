namespace Clarity.AiCoach.Anthropic;

/// <summary>Low-level Anthropic Messages API caller — no prompt-construction or guardrail logic here; both <c>CoachService</c> and <c>Clarity.Worker.Adapters.AiCausalHypothesisAdapter</c> build their own prompts on top of this.</summary>
public interface IAnthropicClient
{
    Task<AnthropicResult> SendMessageAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default);
}
