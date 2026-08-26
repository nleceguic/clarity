namespace Clarity.AiCoach;

/// <summary>
/// Outcome of <see cref="ICoachService.AskAsync"/>. <see cref="Answered"/> covers both a fully
/// citation-verified real answer AND the guardrail's "cannot determine" fallback after two failed
/// attempts (<see cref="Answered.GuardrailFallbackUsed"/> distinguishes them) — both are normal,
/// successful outcomes from the caller's point of view (Spec §19.2: showing the fallback instead of
/// a possibly-hallucinated answer is the guardrail working correctly, not a failure). Only a genuine
/// LLM provider failure (network/timeout/non-2xx) is <see cref="ProviderUnavailable"/>.
/// </summary>
public abstract record CoachAnswerResult
{
    private CoachAnswerResult()
    {
    }

    public sealed record Answered(string Response, IReadOnlyList<Guid> CitedIds, bool GuardrailFallbackUsed) : CoachAnswerResult;

    public sealed record ProviderUnavailable(string Reason) : CoachAnswerResult;
}
