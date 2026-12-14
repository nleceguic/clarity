using Clarity.AiCoach.Context;
using Clarity.AiCoach.Guardrails;
using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Api.Controllers;
using Clarity.Api.Services;
using Clarity.Contracts.Matches;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Domain.Knowledge;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Clarity.Api.IntegrationTests.Services;

/// <summary>
/// Runs the real on-demand analysis pipeline over the Phase 9a decision fixture against Postgres, then
/// reads the result back through the decisions endpoint and the AI Coach context builder: every decision
/// point must carry the knowledge persisted at its exact timestamp, and those row ids must be citable.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class DecisionKnowledgeSnapshotTests(PostgresFixture fixture)
{
    private const string FixturePuuid = "puuid-d1";

    private static string LoadFixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Decisions", name));

    private async Task<(Player Player, Match Match, Participant Participant)> SeedAndAnalyzeAsync()
    {
        // The fixture's observer puuid is rewritten so each test seeds a distinct account.
        var puuid = $"b1-{Guid.CreateVersion7()}";
        var matchJson = LoadFixture("match.json").Replace(FixturePuuid, puuid, StringComparison.Ordinal);
        var timelineJson = LoadFixture("timeline.json").Replace(FixturePuuid, puuid, StringComparison.Ordinal);

        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Knowledge Test", Email = $"knowledge-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Puuid = puuid,
            RiotGameName = "Knowledge Test",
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
        var participant = new Participant
        {
            Id = Guid.CreateVersion7(),
            MatchId = match.Id,
            AccountId = account.Id,
            Puuid = puuid,
            ChampionId = 64,
            ChampionName = "Lee Sin",
            TeamId = 100,
            Role = Role.Jungle,
            Win = true,
        };

        await using (var seedContext = fixture.CreateDbContext())
        {
            seedContext.Players.Add(player);
            seedContext.Accounts.Add(account);
            seedContext.Matches.Add(match);
            seedContext.Entry(match).Property("RawMatchJson").CurrentValue = matchJson;
            seedContext.Entry(match).Property("RawTimelineJson").CurrentValue = timelineJson;
            seedContext.Participants.Add(participant);
            await seedContext.SaveChangesAsync();
        }

        await using (var analysisContext = fixture.CreateDbContext())
        {
            var runner = new MatchAnalysisRunner(
                analysisContext,
                new GameStateReconstructor(),
                new ReconstructedTimelineRepository(analysisContext),
                new PlayerKnowledgeEngine(),
                new ParticipantRepository(analysisContext),
                new PlayerKnowledgeStateRepository(analysisContext),
                new DecisionPointDetector(),
                new DecisionScorer(),
                new DecisionQualityClassifier(),
                new ErrorClassifier(),
                new StrengthClassifier(),
                new DecisionPointRepository(analysisContext),
                NullLogger<MatchAnalysisRunner>.Instance);
            Assert.True(await runner.AnalyzeAsync(match.Id));
        }

        return (player, match, participant);
    }

    [Fact]
    public async Task AnalyzeThenGetDecisions_EveryDecisionCarriesItsPersistedKnowledgeSnapshot()
    {
        var (player, match, participant) = await SeedAndAnalyzeAsync();

        await using var dbContext = fixture.CreateDbContext();
        var rows = await new PlayerKnowledgeStateRepository(dbContext).GetByParticipantAsync(participant.Id);
        var controller = new MatchesController(
            new MatchRepository(dbContext),
            new AccountRepository(dbContext),
            new ParticipantRepository(dbContext),
            new ReconstructedTimelineRepository(dbContext),
            new DecisionPointRepository(dbContext),
            new InsightRepository(dbContext),
            new PlayerKnowledgeStateRepository(dbContext))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        TestAuthentication.SetCallerPlayerId(controller.HttpContext, player.Id);

        var result = await controller.GetDecisions(match.Id, CancellationToken.None);

        var decisions = Assert.IsAssignableFrom<IEnumerable<DecisionPointResponse>>(Assert.IsType<OkObjectResult>(result).Value).ToList();
        Assert.Equal([120000L, 600000L, 660000L, 725000L, 785000L], decisions.Select(d => d.TimestampMs));

        // 725000 and 785000 are not minute boundaries: before this change nothing was stored there.
        Assert.Contains(rows, r => r.TimestampMs == 725000);
        Assert.Contains(rows, r => r.TimestampMs == 785000);

        foreach (var decision in decisions)
        {
            var snapshot = decision.KnowledgeSnapshot;
            Assert.True(snapshot.IsAvailable, $"No knowledge snapshot at {decision.TimestampMs}ms.");
            Assert.Equal(decision.TimestampMs, snapshot.TimestampMs);

            var jungler = Assert.IsType<EnemyJunglerKnowledgeResponse>(snapshot.EnemyJungler);
            Assert.NotNull(jungler.ObservationId);
            Assert.Contains(jungler.State, new[] { "Observed", "LastKnown", "Inferred", "Unknown" });
            Assert.NotNull(jungler.Confidence);
            if (jungler.State == "Unknown")
            {
                Assert.Null(jungler.LastSeenTimestampMs);
                Assert.Null(jungler.LastSeenRegion);
            }
            else
            {
                Assert.NotNull(jungler.LastSeenTimestampMs);
                Assert.NotNull(jungler.LastSeenRegion);
            }

            // Enemy jungler runs Smite (11) + Flash (4); no cast is ever visible in Timeline-V5.
            Assert.Equal(["Flash", "Smite"], snapshot.EnemySummonerSpells.Select(s => s.Spell));
            Assert.All(snapshot.EnemySummonerSpells, s => Assert.Equal("Unknown", s.State));

            Assert.InRange(snapshot.Observations.Count, 3, 5);
            Assert.Equal(KnowledgeSubjects.EnemyJunglerPosition, snapshot.Observations[0].Subject);
            Assert.All(snapshot.Observations, o => Assert.Contains(rows, r => r.Id == o.Id && r.TimestampMs == decision.TimestampMs));
        }
    }

    [Fact]
    public async Task CoachContext_MatchScoped_IncludesKnowledgeRowIdsAsCitableIds()
    {
        var (player, match, _) = await SeedAndAnalyzeAsync();

        await using var dbContext = fixture.CreateDbContext();
        var builder = BuildCoachContextBuilder(dbContext);

        var context = await builder.BuildAsync(player.Id, match.Id);

        var matchContext = Assert.IsType<MatchContext>(context.Match);
        Assert.NotEmpty(matchContext.Decisions);
        Assert.All(matchContext.Decisions, d => Assert.True(d.Knowledge?.IsAvailable));

        var junglerId = matchContext.Decisions[0].Knowledge!.EnemyJungler!.ObservationId!.Value;
        var flashId = matchContext.Decisions[0].Knowledge!.EnemySummonerSpells[0].ObservationId;
        Assert.Contains(junglerId, context.AllCitableIds);
        Assert.Contains(flashId, context.AllCitableIds);

        var allowed = context.AllCitableIds.ToHashSet();
        Assert.True(ClaimVerifier.Verify($"You could not have known where the enemy jungler was [cite:{junglerId}].", allowed).IsValid);
        Assert.False(ClaimVerifier.Verify($"The enemy jungler was top side [cite:{Guid.NewGuid()}].", allowed).IsValid);
    }

    [Fact]
    public async Task CoachContext_NoMatchId_HasNoKnowledgeIds()
    {
        var (player, _, participant) = await SeedAndAnalyzeAsync();

        await using var dbContext = fixture.CreateDbContext();
        var rowIds = (await new PlayerKnowledgeStateRepository(dbContext).GetByParticipantAsync(participant.Id)).Select(r => r.Id).ToHashSet();

        var context = await BuildCoachContextBuilder(dbContext).BuildAsync(player.Id, matchId: null);

        Assert.Null(context.Match);
        Assert.DoesNotContain(context.AllCitableIds, rowIds.Contains);
    }

    private static CoachContextBuilder BuildCoachContextBuilder(ClarityDbContext dbContext) => new(
        new PlayerProfileRepository(dbContext),
        new PatternRepository(dbContext),
        new RootCauseRepository(dbContext),
        new PreventionRuleRepository(dbContext),
        new TrainingGoalRepository(dbContext),
        new MatchRepository(dbContext),
        new AccountRepository(dbContext),
        new ParticipantRepository(dbContext),
        new DecisionPointRepository(dbContext),
        new InsightRepository(dbContext),
        new PlayerKnowledgeStateRepository(dbContext));
}
