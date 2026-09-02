namespace Clarity.AiCoach;

public interface ICoachService
{
    /// <summary><paramref name="matchId"/> is optional context when the question is about one specific match (Spec §27's "Why did I lose match X?"). <paramref name="locale"/> steers the system prompt's response language ("es" or "en"); the guardrail sentence <see cref="Guardrails.SystemPromptTemplates.CannotDetermineSentence"/> itself stays English regardless, since <see cref="Guardrails.ClaimVerifier"/> matches it literally.</summary>
    Task<CoachAnswerResult> AskAsync(Guid playerId, string question, Guid? matchId, string locale = "en", CancellationToken cancellationToken = default);
}
