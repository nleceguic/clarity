namespace Clarity.Contracts.Coach;

/// <summary>
/// POST /api/v1/coach/ask's request body. <see cref="MatchId"/> is optional — supplied when the
/// question is about one specific match (Spec §27's "Why did I lose match X?"); Phase 15 does not
/// implement free-text match-reference parsing, so the caller (frontend) is expected to pass the id
/// explicitly when the user is asking about a match they're currently viewing.
/// </summary>
public sealed record AskCoachRequest(string Question, Guid? MatchId = null);
