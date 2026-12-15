using Clarity.Ingestion.MatchIngestion;

namespace Clarity.Api.IntegrationTests.Fakes;

/// <summary>Hand-written test double (no mocking framework, per this repo's convention) — returns a canned result without touching the Riot API or rate limiter.</summary>
public sealed class StubMatchIngestionJob(MatchIngestionResult result) : IMatchIngestionJob
{
    public Guid? LastAccountId { get; private set; }
    public int? LastCount { get; private set; }

    public Task<MatchIngestionResult> IngestRecentMatchesAsync(Guid accountId, int count = 20, CancellationToken cancellationToken = default, IMatchIngestionProgress? progress = null)
    {
        LastAccountId = accountId;
        LastCount = count;
        return Task.FromResult(result);
    }
}
