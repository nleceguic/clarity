using Clarity.AiCoach.Context;

namespace Clarity.AiCoach.Evals;

/// <summary>
/// One golden eval example (Spec §27 point 8 / Phase 15 step 7): a question, a constructed
/// structured-insight context (built the same way <see cref="Context.CoachContextBuilder"/> would
/// have assembled it from real persisted rows — see <see cref="GoldenDataset"/>'s doc comment for
/// why these are hand-constructed rather than read from a live database), the response the model is
/// expected to produce for that context (used when no live Anthropic API key is configured — see
/// <see cref="EvalRunner"/>), and a description of what a valid answer must and must not contain.
/// </summary>
public sealed record GoldenExample(
    string Name,
    string Question,
    Guid? MatchId,
    CoachContext Context,
    string ExpectedGoodResponse,
    IReadOnlyList<string> MustContain,
    IReadOnlyList<string> MustNotContain);
