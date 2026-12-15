using System.Net;
using System.Text.Json;
using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Api.Services;
using Clarity.Domain.Entities;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Clarity.Api.IntegrationTests.MatchIngestion;

/// <summary>
/// Two linked players in the same match: the first ingests and analyzes it; when the second ingests,
/// the stored match must gain their participant row (from the stored JSON, without fetching the match
/// again) and re-running analysis must cover them without touching the first player's rows.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class LinkExistingMatchIntegrationTests(PostgresFixture fixture)
{
    private sealed class NoOpLimiter : ITokenBucketLimiter
    {
        public Task WaitForSlotAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void ReportRateLimited(TimeSpan? retryAfter)
        {
        }
    }

    private static MatchIngestionJob BuildIngestionJob(ClarityDbContext dbContext, string riotMatchId, List<string> requestedPaths)
    {
        var handler = new FixtureHttpMessageHandler(request =>
        {
            requestedPaths.Add(request.RequestUri!.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new[] { riotMatchId }), System.Text.Encoding.UTF8, "application/json"),
            };
        });
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(new HttpClient(handler)),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));

        return new MatchIngestionJob(
            riotClient, new AccountRepository(dbContext), new MatchRepository(dbContext), new ParticipantRepository(dbContext),
            new NoOpLimiter(), new MatchIngestionOptions(), NullLogger<MatchIngestionJob>.Instance);
    }

    private async Task AnalyzeAsync(Guid matchId)
    {
        await using var dbContext = fixture.CreateDbContext();
        var runner = new MatchAnalysisRunner(
            dbContext, new GameStateReconstructor(), new ReconstructedTimelineRepository(dbContext), new PlayerKnowledgeEngine(),
            new ParticipantRepository(dbContext), new PlayerKnowledgeStateRepository(dbContext), new DecisionPointDetector(),
            new DecisionScorer(), new DecisionQualityClassifier(), new ErrorClassifier(), new StrengthClassifier(),
            new DecisionPointRepository(dbContext), NullLogger<MatchAnalysisRunner>.Instance);
        Assert.True(await runner.AnalyzeAsync(matchId));
    }

    private async Task<(int DecisionPoints, int KnowledgeStates)> CountAsync(Guid participantId)
    {
        await using var db = fixture.CreateDbContext();
        return (
            await db.DecisionPoints.CountAsync(d => d.ParticipantId == participantId),
            await db.PlayerKnowledgeStates.CountAsync(k => k.ParticipantId == participantId));
    }

    private async Task<Account> SeedTeammateAccountAsync(Participant observer)
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Teammate", Email = $"teammate-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Puuid = FixtureMatchSeeder.TeammatePuuid(observer),
            RiotGameName = "Teammate",
            RiotTagLine = "NA1",
            Region = "na1",
            IsVerified = true,
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        };
        dbContext.Players.Add(player);
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync();
        return account;
    }

    [Fact]
    public async Task SecondLinkedPlayer_IngestingStoredMatch_GetsParticipantAndAnalysis_FirstPlayerUntouched()
    {
        var (_, match, observer) = await FixtureMatchSeeder.SeedAsync(fixture);
        await AnalyzeAsync(match.Id);
        var observerBefore = await CountAsync(observer.Id);
        var teammateAccount = await SeedTeammateAccountAsync(observer);

        var requestedPaths = new List<string>();
        MatchIngestionResult result;
        await using (var dbContext = fixture.CreateDbContext())
        {
            result = await BuildIngestionJob(dbContext, match.RiotMatchId, requestedPaths).IngestRecentMatchesAsync(teammateAccount.Id, count: 1);
        }

        Assert.Equal(0, result.NewMatchesIngested);
        Assert.Equal([match.Id], result.LinkedExistingMatchIds);
        Assert.All(requestedPaths, path => Assert.EndsWith("/ids", path));

        Participant teammate;
        await using (var readContext = fixture.CreateDbContext())
        {
            teammate = await readContext.Participants.SingleAsync(p => p.MatchId == match.Id && p.AccountId == teammateAccount.Id);
        }

        Assert.Equal(teammateAccount.Puuid, teammate.Puuid);
        Assert.Equal(100, teammate.TeamId);

        await AnalyzeAsync(match.Id);

        Assert.Equal(observerBefore, await CountAsync(observer.Id));
        Assert.True((await CountAsync(teammate.Id)).KnowledgeStates > 0);

        await using (var dbContext = fixture.CreateDbContext())
        {
            var again = await BuildIngestionJob(dbContext, match.RiotMatchId, requestedPaths).IngestRecentMatchesAsync(teammateAccount.Id, count: 1);
            Assert.Empty(again.LinkedExistingMatchIds);
        }
    }
}
