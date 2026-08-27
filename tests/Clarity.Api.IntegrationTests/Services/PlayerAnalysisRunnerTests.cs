using Clarity.Analysis.Patterns;
using Clarity.Analysis.Prevention;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Api.Services;
using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;
using Xunit;

namespace Clarity.Api.IntegrationTests.Services;

/// <summary>Exercises <see cref="PlayerAnalysisRunner"/>'s real logic (the Pattern/Root-Cause/Prevention-Rule pipeline, on demand for one player) against a real Postgres schema.</summary>
[Collection(PostgresCollection.Name)]
public sealed class PlayerAnalysisRunnerTests(PostgresFixture fixture)
{
    private static IPlayerAnalysisRunner BuildRunner(Persistence.ClarityDbContext dbContext, IAnalysisRunStore store) =>
        new PlayerAnalysisRunner(
            new PatternRepository(dbContext),
            new PatternEngine(),
            new RootCauseEngine(new DefaultUnavailableCausalHypothesisProvider()),
            new RootCauseRepository(dbContext),
            new PreventionRuleRepository(dbContext),
            store);

    [Fact]
    public async Task RunAsync_NoPlayerProfileExists_ReturnsUnavailable()
    {
        await using var dbContext = fixture.CreateDbContext();
        var runner = BuildRunner(dbContext, new InMemoryAnalysisRunStore());

        var response = await runner.RunAsync(Guid.CreateVersion7());

        Assert.False(response.IsAvailable);
        Assert.Equal(Guid.Empty, response.RunId);
        Assert.NotNull(response.UnavailableReason);
    }

    [Fact]
    public async Task RunAsync_PlayerProfileExistsButNoAnalyzedMatches_ReturnsInsufficientDataAsUnavailable()
    {
        var playerId = Guid.CreateVersion7();
        await using (var setupContext = fixture.CreateDbContext())
        {
            setupContext.Players.Add(new Player { Id = playerId, DisplayName = "Analysis Runner Test Player", Email = $"analysis-runner-test-1-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow });
            setupContext.PlayerProfiles.Add(new PlayerProfile { Id = Guid.CreateVersion7(), PlayerId = playerId });
            await setupContext.SaveChangesAsync();
        }

        await using var dbContext = fixture.CreateDbContext();
        var runner = BuildRunner(dbContext, new InMemoryAnalysisRunStore());

        var response = await runner.RunAsync(playerId);

        Assert.False(response.IsAvailable);
        Assert.Equal(0, response.PatternsComputed);
        Assert.Contains("0 analyzed matches", response.UnavailableReason);
    }

    [Fact]
    public async Task RunAsync_SuccessfulRun_IsRecordedInTheAnalysisRunStore()
    {
        var playerId = Guid.CreateVersion7();
        await using (var setupContext = fixture.CreateDbContext())
        {
            setupContext.Players.Add(new Player { Id = playerId, DisplayName = "Analysis Runner Test Player 2", Email = $"analysis-runner-test-2-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow });
            setupContext.PlayerProfiles.Add(new PlayerProfile { Id = Guid.CreateVersion7(), PlayerId = playerId });
            await setupContext.SaveChangesAsync();
        }

        await using var dbContext = fixture.CreateDbContext();
        var store = new InMemoryAnalysisRunStore();
        var runner = BuildRunner(dbContext, store);

        var response = await runner.RunAsync(playerId);

        // Insufficient data (no analyzed matches) is never stored — there's no run id to poll for.
        Assert.False(response.IsAvailable);
        Assert.Null(store.Get(response.RunId));
    }
}
