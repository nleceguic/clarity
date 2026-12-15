using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Patterns;
using Clarity.Analysis.Prevention;
using Clarity.Api.IntegrationTests;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Persistence;
using Clarity.Persistence.Locking;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Analysis;
using Clarity.Worker.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Clarity.Worker.IntegrationTests.Jobs;

/// <summary>
/// The hourly job used to ingest and recompute patterns without ever analyzing what it ingested, so a
/// match the Worker stored first stayed without decision points for good. It must now analyze every
/// stored match that still has an unanalyzed participant.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class RecurringIngestionSchedulerTests(PostgresFixture fixture)
{
    /// <summary>Ingestion is not under test here: matches are seeded straight into the database.</summary>
    private sealed class NoNewMatchesIngestionJob : IMatchIngestionJob
    {
        public Task<MatchIngestionResult> IngestRecentMatchesAsync(Guid accountId, int count = 20, CancellationToken cancellationToken = default, IMatchIngestionProgress? progress = null) =>
            Task.FromResult(new MatchIngestionResult(0, 0, 0, 0, 0, [], [], []));
    }

    private static RecurringIngestionScheduler BuildScheduler(ClarityDbContext dbContext)
    {
        var orchestrator = new AnalysisPipelineOrchestrator(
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

        return new RecurringIngestionScheduler(
            dbContext, new NoNewMatchesIngestionJob(), new MatchRepository(dbContext), orchestrator,
            NullLogger<RecurringIngestionScheduler>.Instance);
    }

    private async Task RunHourlyJobAsync()
    {
        await using var dbContext = fixture.CreateDbContext();
        await BuildScheduler(dbContext).RunForAllLinkedAccountsAsync();
    }

    private async Task<(int DecisionPoints, int KnowledgeStates)> CountAsync(Guid participantId)
    {
        await using var db = fixture.CreateDbContext();
        return (
            await db.DecisionPoints.CountAsync(d => d.ParticipantId == participantId),
            await db.PlayerKnowledgeStates.CountAsync(k => k.ParticipantId == participantId));
    }

    private async Task<List<Guid>> PendingAsync()
    {
        await using var db = fixture.CreateDbContext();
        return await new MatchRepository(db).GetIdsWithUnanalyzedParticipantsAsync(Clarity.Worker.Analysis.CurrentAnalysisVersions.Value);
    }

    [Fact]
    public async Task RunForAllLinkedAccounts_StoredUnanalyzedMatch_IsAnalyzedOnceAndNoLongerPending()
    {
        var (_, match, participant) = await FixtureMatchSeeder.SeedAsync(fixture);
        Assert.Contains(match.Id, await PendingAsync());

        await RunHourlyJobAsync();
        var afterFirst = await CountAsync(participant.Id);

        Assert.Equal(5, afterFirst.DecisionPoints);
        Assert.True(afterFirst.KnowledgeStates > 0);
        Assert.DoesNotContain(match.Id, await PendingAsync());

        await RunHourlyJobAsync();
        Assert.Equal(afterFirst, await CountAsync(participant.Id));
    }

    [Fact]
    public async Task GetIdsWithUnanalyzedParticipants_ExcludesMatchesWithoutRawJson()
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "No Raw", Email = $"no-raw-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Puuid = $"no-raw-{Guid.CreateVersion7()}",
            RiotGameName = "No Raw",
            RiotTagLine = "NA1",
            Region = "na1",
            IsVerified = true,
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        };
        var match = new Match
        {
            Id = Guid.CreateVersion7(),
            RiotMatchId = $"NA1_{Guid.CreateVersion7()}",
            GameVersion = "14.23.601.1234",
            QueueId = 420,
            GameStartUtc = DateTimeOffset.UtcNow,
            DurationSeconds = 1800,
        };
        dbContext.Players.Add(player);
        dbContext.Accounts.Add(account);
        dbContext.Matches.Add(match);
        dbContext.Participants.Add(new Participant
        {
            Id = Guid.CreateVersion7(),
            MatchId = match.Id,
            AccountId = account.Id,
            Puuid = account.Puuid,
            ChampionId = 64,
            ChampionName = "Lee Sin",
            TeamId = 100,
            Role = Role.Jungle,
            Win = true,
        });
        await dbContext.SaveChangesAsync();

        Assert.DoesNotContain(match.Id, await PendingAsync());
    }
}
