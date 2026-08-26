namespace Clarity.Contracts.Coach;

/// <summary>
/// POST /api/v1/coach/ask's response body (Phase 15). <see cref="GuardrailFallbackUsed"/> is true
/// when the model's answer failed citation verification twice and <see cref="Answer"/> is the fixed
/// "cannot determine" sentence rather than a real (possibly-hallucinated) answer — Spec §19.2's
/// guardrail working as intended, not an error.
/// </summary>
public sealed record AskCoachResponse(string Answer, IReadOnlyList<Guid> CitedIds, bool GuardrailFallbackUsed, DateTimeOffset AnsweredAtUtc);
