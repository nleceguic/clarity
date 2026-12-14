using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Api.Services;
using Clarity.Domain.Entities;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Clarity.Api.IntegrationTests.Services;

[Collection(PostgresCollection.Name)]
public sealed class MatchAnalysisRunnerTests(PostgresFixture fixture)
{
    private sealed record RowCounts(int DecisionPoints, int Decisions, int Alternatives, int Errors, int Strengths, int KnowledgeStates);

    private static MatchAnalysisRunner BuildRunner(ClarityDbContext dbContext) => new(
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
        new DecisionPointRepository(dbContext),
        NullLogger<MatchAnalysisRunner>.Instance);

    private async Task<bool> AnalyzeAsync(Guid matchId)
    {
        await using var dbContext = fixture.CreateDbContext();
        return await BuildRunner(dbContext).AnalyzeAsync(matchId);
    }

    private async Task<RowCounts> CountAsync(Guid participantId)
    {
        await using var db = fixture.CreateDbContext();
        var decisionPointIds = await db.DecisionPoints.Where(d => d.ParticipantId == participantId).Select(d => d.Id).ToListAsync();
        return new RowCounts(
            decisionPointIds.Count,
            await db.Set<Decision>().CountAsync(d => decisionPointIds.Contains(d.DecisionPointId)),
            await db.Set<Alternative>().CountAsync(a => decisionPointIds.Contains(a.DecisionPointId)),
            await db.Set<Error>().CountAsync(e => decisionPointIds.Contains(e.DecisionPointId)),
            await db.Set<Strength>().CountAsync(s => decisionPointIds.Contains(s.DecisionPointId)),
            await db.PlayerKnowledgeStates.CountAsync(k => k.ParticipantId == participantId));
    }

    [Fact]
    public async Task AnalyzeAsync_SameMatchTwice_DoesNotDuplicateAnalysisRows()
    {
        var (_, match, participant) = await FixtureMatchSeeder.SeedAsync(fixture);

        Assert.True(await AnalyzeAsync(match.Id));
        var afterFirst = await CountAsync(participant.Id);

        Assert.True(await AnalyzeAsync(match.Id));
        var afterSecond = await CountAsync(participant.Id);

        Assert.Equal(5, afterFirst.DecisionPoints);
        Assert.True(afterFirst.KnowledgeStates > 0);
        Assert.Equal(afterFirst, afterSecond);
    }
}
