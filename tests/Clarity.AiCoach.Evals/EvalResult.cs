namespace Clarity.AiCoach.Evals;

public sealed record EvalResult(
    string Name,
    bool Passed,
    string Mode,
    string Response,
    IReadOnlyList<Guid> CitedIds,
    bool GuardrailFallbackUsed,
    IReadOnlyList<string> FailureReasons);
