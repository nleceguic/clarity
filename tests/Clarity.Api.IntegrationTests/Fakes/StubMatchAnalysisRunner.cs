using Clarity.Api.Services;

namespace Clarity.Api.IntegrationTests.Fakes;

/// <summary>Hand-written test double (no mocking framework, per this repo's convention) — returns a canned result without touching the database or analysis engines.</summary>
public sealed class StubMatchAnalysisRunner(bool result = true) : IMatchAnalysisRunner
{
    public List<Guid> AnalyzedMatchIds { get; } = [];

    public Task<bool> AnalyzeAsync(Guid matchId, CancellationToken cancellationToken = default)
    {
        AnalyzedMatchIds.Add(matchId);
        return Task.FromResult(result);
    }
}
