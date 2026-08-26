namespace Clarity.AiCoach;

public interface ICoachService
{
    /// <summary><paramref name="matchId"/> is optional context when the question is about one specific match (Spec §27's "Why did I lose match X?").</summary>
    Task<CoachAnswerResult> AskAsync(Guid playerId, string question, Guid? matchId, CancellationToken cancellationToken = default);
}
