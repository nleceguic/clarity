using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Patterns;
using Clarity.Analysis.Prevention;
using Clarity.Api.IntegrationTests;
using Clarity.Domain.Entities;
using Clarity.Persistence;
using Clarity.Persistence.Locking;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Analysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Clarity.Worker.IntegrationTests.Analysis;

[Collection(PostgresCollection.Name)]
public sealed class AnalysisPipelineOrchestratorTests(PostgresFixture fixture)
{
    private static AnalysisPipelineOrchestrator BuildOrchestrator(ClarityDbContext dbContext) => new(
        dbContext,
        new GameStateReconstructor(),
        new ReconstructedTimelineRepository(dbContext),
        new PlayerKnowledgeEngine(),
        new ParticipantRepository(dbContext),
        new PlayerKnowledgeStateRepository(dbContext),
        new DecisionPointDetector(),
        new DecisionScorer(),
        new DecisionQualityClassifier(),
        new ErrorClassifier(),
        new StrengthClassifier(),
        new PatternEngine(),
        new RootCauseEngine(new DefaultUnavailableCausalHypothesisProvider()),
        new DecisionPointRepository(dbContext),
        new PatternRepository(dbContext),
        new RootCauseRepository(dbContext),
        new PreventionRuleRepository(dbContext),
        new PlayerRepository(dbContext),
        new PostgresAdvisoryLock(dbContext),
        NullLogger<AnalysisPipelineOrchestrator>.Instance);

    private async Task<bool> RunAsync(Guid matchId)
    {
        await using var dbContext = fixture.CreateDbContext();
        return await BuildOrchestrator(dbContext).ReconstructAndPersistAsync(matchId);
    }

    private async Task<(int DecisionPoints, int Decisions, int Errors, int Strengths, int KnowledgeStates)> CountAsync(Guid participantId)
    {
        await using var db = fixture.CreateDbContext();
        var decisionPointIds = await db.DecisionPoints.Where(d => d.ParticipantId == participantId).Select(d => d.Id).ToListAsync();
        return (
            decisionPointIds.Count,
            await db.Set<Decision>().CountAsync(d => decisionPointIds.Contains(d.DecisionPointId)),
            await db.Set<Error>().CountAsync(e => decisionPointIds.Contains(e.DecisionPointId)),
            await db.Set<Strength>().CountAsync(s => decisionPointIds.Contains(s.DecisionPointId)),
            await db.PlayerKnowledgeStates.CountAsync(k => k.ParticipantId == participantId));
    }

    [Fact]
    public async Task ReconstructAndPersistAsync_SameMatchTwice_DoesNotDuplicateAnalysisRows()
    {
        var (_, match, participant) = await FixtureMatchSeeder.SeedAsync(fixture);

        Assert.True(await RunAsync(match.Id));
        var afterFirst = await CountAsync(participant.Id);

        Assert.True(await RunAsync(match.Id));
        var afterSecond = await CountAsync(participant.Id);

        Assert.Equal(5, afterFirst.DecisionPoints);
        Assert.True(afterFirst.KnowledgeStates > 0);
        Assert.Equal(afterFirst, afterSecond);
    }

    [Fact]
    public async Task ReconstructAndPersistAsync_SameMatchConcurrently_DoesNotDuplicateAnalysisRows()
    {
        var (_, match, participant) = await FixtureMatchSeeder.SeedAsync(fixture);

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => RunAsync(match.Id))));

        Assert.All(results, Assert.True);
        var counts = await CountAsync(participant.Id);
        Assert.Equal(5, counts.DecisionPoints);
        Assert.Equal(5, counts.Decisions);
    }
}
