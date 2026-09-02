using Clarity.AiCoach;

namespace Clarity.Api.IntegrationTests.Fakes;

public sealed class StubCoachService(CoachAnswerResult result) : ICoachService
{
    public Guid? LastPlayerId { get; private set; }
    public string? LastQuestion { get; private set; }
    public Guid? LastMatchId { get; private set; }

    public Task<CoachAnswerResult> AskAsync(Guid playerId, string question, Guid? matchId, string locale = "en", CancellationToken cancellationToken = default)
    {
        LastPlayerId = playerId;
        LastQuestion = question;
        LastMatchId = matchId;
        return Task.FromResult(result);
    }
}
