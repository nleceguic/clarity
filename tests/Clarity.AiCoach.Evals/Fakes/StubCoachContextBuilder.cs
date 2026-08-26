using Clarity.AiCoach.Context;

namespace Clarity.AiCoach.Evals.Fakes;

internal sealed class StubCoachContextBuilder(CoachContext context) : ICoachContextBuilder
{
    public Task<CoachContext> BuildAsync(Guid playerId, Guid? matchId, CancellationToken cancellationToken = default) =>
        Task.FromResult(context);
}
