using Clarity.Api.Services;
using Clarity.Contracts.Analysis;

namespace Clarity.Api.IntegrationTests.Fakes;

public sealed class StubPlayerAnalysisRunner(AnalysisRunResponse response) : IPlayerAnalysisRunner
{
    public Guid? LastPlayerId { get; private set; }

    public Task<AnalysisRunResponse> RunAsync(Guid playerId, string locale = "en", CancellationToken cancellationToken = default)
    {
        LastPlayerId = playerId;
        return Task.FromResult(response);
    }
}
