using Clarity.Api.Controllers;
using Clarity.Contracts.Matches;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Domain.Knowledge;
using Clarity.Domain.ValueObjects;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Clarity.Api.IntegrationTests.Controllers;

[Collection(PostgresCollection.Name)]
public sealed class MatchesControllerTests(PostgresFixture fixture)
{
    private static MatchesController BuildController(Persistence.ClarityDbContext dbContext, Guid callerPlayerId)
    {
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
        TestAuthentication.SetCallerPlayerId(controller.HttpContext, callerPlayerId);
        return controller;
    }

    private static async Task<(Player Player, Account Account, Match Match, Participant Participant)> SeedOwnedMatchAsync(
        Persistence.ClarityDbContext dbContext)
    {
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Matches Test Player", Email = $"matches-test-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Puuid = Guid.CreateVersion7().ToString(),
            RiotGameName = "Matches Test",
            RiotTagLine = "EUW",
            Region = "euw1",
            IsVerified = true,
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        };
        var match = new Match
        {
            Id = Guid.CreateVersion7(),
            RiotMatchId = $"EUW1_{Guid.CreateVersion7()}",
            GameVersion = "15.16.1",
            QueueId = 420,
            GameStartUtc = DateTimeOffset.UtcNow,
            DurationSeconds = 1800,
        };
        var participant = new Participant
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
        };

        dbContext.Players.Add(player);
        dbContext.Accounts.Add(account);
        dbContext.Matches.Add(match);
        dbContext.Participants.Add(participant);
        await dbContext.SaveChangesAsync();

        return (player, account, match, participant);
    }

    [Fact]
    public async Task GetMatches_ReturnsOnlyTheCallersOwnMatches()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (player, _, match, _) = await SeedOwnedMatchAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetMatches(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsAssignableFrom<IEnumerable<MatchSummaryResponse>>(okResult.Value).ToList();
        Assert.Single(response);
        Assert.Equal(match.Id, response[0].MatchId);
    }

    private async Task<MatchSummaryResponse> GetSingleMatchSummaryAsync(Guid playerId)
    {
        await using var dbContext = fixture.CreateDbContext();
        var result = await BuildController(dbContext, playerId).GetMatches(CancellationToken.None);
        var okResult = Assert.IsType<OkObjectResult>(result);
        return Assert.Single(Assert.IsAssignableFrom<IEnumerable<MatchSummaryResponse>>(okResult.Value));
    }

    private static DecisionPoint QualityRow(
        Guid participantId, int timestampMs, DecisionQualityLevel level, decimal confidence, EngineVersion version) => new()
        {
            Id = Guid.CreateVersion7(),
            ParticipantId = participantId,
            TimestampMs = timestampMs,
            Type = DecisionPointType.Gank,
            ObservableScore = new Confidence(0.4m),
            TrueStateScore = new Confidence(0.2m),
            Quality = new DecisionQuality(level, new Confidence(confidence)),
            Confidence = new Confidence(0.1m),
            EngineVersion = version,
        };

    [Fact]
    public async Task GetMatches_SummarizesDecisionQualityOfTheLatestEngineVersionOnly()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (player, _, _, participant) = await SeedOwnedMatchAsync(seedContext);
        // 1.10.0 is newer than 1.9.0, although it sorts first as text.
        var older = new EngineVersion(1, 9, 0);
        var latest = new EngineVersion(1, 10, 0);
        seedContext.DecisionPoints.AddRange(
            QualityRow(participant.Id, 60_000, DecisionQualityLevel.Critical, 0.10m, older),
            QualityRow(participant.Id, 60_000, DecisionQualityLevel.Good, 0.80m, latest),
            QualityRow(participant.Id, 120_000, DecisionQualityLevel.Bad, 0.60m, latest),
            QualityRow(participant.Id, 180_000, DecisionQualityLevel.Good, 0.75m, latest));
        await seedContext.SaveChangesAsync();

        var summary = await GetSingleMatchSummaryAsync(player.Id);

        Assert.Equal(3, summary.DecisionCount);
        Assert.Equal(
            [new QualityLevelCountResponse("Bad", 1), new QualityLevelCountResponse("Good", 2)], summary.QualityDistribution);
        Assert.Equal(0.72m, summary.QualityConfidence);
    }

    [Fact]
    public async Task GetMatches_NotAnalyzedYet_HasNullDecisionCount()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (player, _, _, _) = await SeedOwnedMatchAsync(seedContext);

        var summary = await GetSingleMatchSummaryAsync(player.Id);

        Assert.Null(summary.DecisionCount);
        Assert.Empty(summary.QualityDistribution);
        Assert.Null(summary.QualityConfidence);
    }

    [Fact]
    public async Task GetMatches_AnalyzedWithoutDecisionPoints_HasZeroDecisionCount()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (player, _, _, participant) = await SeedOwnedMatchAsync(seedContext);
        seedContext.ParticipantAnalyses.Add(new ParticipantAnalysis
        {
            ParticipantId = participant.Id,
            DecisionEngineVersion = new EngineVersion(1, 0, 0),
            KnowledgeEngineVersion = new EngineVersion(1, 0, 0),
            AnalyzedAtUtc = DateTimeOffset.UtcNow,
        });
        await seedContext.SaveChangesAsync();

        var summary = await GetSingleMatchSummaryAsync(player.Id);

        Assert.Equal(0, summary.DecisionCount);
        Assert.Empty(summary.QualityDistribution);
        Assert.Null(summary.QualityConfidence);
    }

    [Fact]
    public async Task GetMatch_UnknownId_ReturnsNotFound()
    {
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, Guid.CreateVersion7());

        var result = await controller.GetMatch(Guid.CreateVersion7(), CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetMatch_ExistsButCallerHasNoParticipantInIt_ReturnsForbidden()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (_, _, match, _) = await SeedOwnedMatchAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, Guid.CreateVersion7()); // a different, unrelated player

        var result = await controller.GetMatch(match.Id, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetMatch_OwnMatch_ReturnsDetail()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (player, _, match, participant) = await SeedOwnedMatchAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetMatch(match.Id, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<MatchDetailResponse>(okResult.Value);
        Assert.Equal(match.Id, response.MatchId);
        Assert.Equal(participant.Id, response.ParticipantId);
        Assert.Equal(64, response.ChampionId);
    }

    [Fact]
    public async Task GetTimeline_NoReconstructedTimelineYet_ReturnsExplicitUnavailableShape()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (player, _, match, _) = await SeedOwnedMatchAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetTimeline(match.Id, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<TimelineResponse>(okResult.Value);
        Assert.False(response.IsAvailable);
        Assert.NotNull(response.UnavailableReason);
    }

    [Fact]
    public async Task GetDecisions_NoDecisionPointsYet_ReturnsEmptyList()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (player, _, match, _) = await SeedOwnedMatchAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetDecisions(match.Id, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsAssignableFrom<IEnumerable<DecisionPointResponse>>(okResult.Value);
        Assert.Empty(response);
    }

    private static async Task<DecisionPoint> SeedDecisionPointAsync(Persistence.ClarityDbContext dbContext, Guid participantId, int timestampMs)
    {
        var decisionPoint = new DecisionPoint
        {
            Id = Guid.CreateVersion7(),
            ParticipantId = participantId,
            TimestampMs = timestampMs,
            Type = DecisionPointType.Gank,
            ObservableScore = new Confidence(0.4m),
            TrueStateScore = new Confidence(0.2m),
            Quality = new DecisionQuality(DecisionQualityLevel.Questionable, new Confidence(0.7m)),
            Confidence = new Confidence(0.7m),
            EngineVersion = new EngineVersion(1, 0, 0),
        };
        var decision = new Decision
        {
            Id = Guid.CreateVersion7(),
            DecisionPointId = decisionPoint.Id,
            ActionDescription = "Ganked top lane",
            ActionTimestampMs = timestampMs,
        };

        await new DecisionPointRepository(dbContext).AddAggregateAsync(decisionPoint, decision, [], [], []);
        return decisionPoint;
    }

    private static PlayerKnowledgeState KnowledgeRow(
        Guid participantId, int timestampMs, string subject, KnowledgeState state, string? valueJson,
        InformationSource source = InformationSource.Vision, decimal confidence = 1.0m) => new()
        {
            Id = Guid.CreateVersion7(),
            ParticipantId = participantId,
            TimestampMs = timestampMs,
            Subject = subject,
            State = state,
            ValueJson = valueJson,
            Confidence = new Confidence(confidence),
            Source = source,
            EngineVersion = new EngineVersion(1, 0, 0),
        };

    [Fact]
    public async Task GetDecisions_WithPersistedKnowledge_ReturnsKnowledgeSnapshotPerDecision()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (player, _, match, participant) = await SeedOwnedMatchAsync(seedContext);
        const int lastKnownAt = 1_218_000;
        const int unknownAt = 300_500;
        const int notMaterializedAt = 900_000;
        await SeedDecisionPointAsync(seedContext, participant.Id, lastKnownAt);
        await SeedDecisionPointAsync(seedContext, participant.Id, unknownAt);
        await SeedDecisionPointAsync(seedContext, participant.Id, notMaterializedAt);

        var jungler = KnowledgeRow(participant.Id, lastKnownAt, KnowledgeSubjects.EnemyJunglerPosition, KnowledgeState.LastKnown,
            """{"region":"TOP_LANE","lastSeenTimestamp":1200000,"secondsAgo":18}""");
        var flash = KnowledgeRow(participant.Id, lastKnownAt, "ENEMY_JUNGLER_FLASH", KnowledgeState.Unknown,
            """{"spell":"Flash","secondsUntilReady":null}""");
        var smite = KnowledgeRow(participant.Id, lastKnownAt, "ENEMY_JUNGLER_SMITE", KnowledgeState.Unknown,
            """{"spell":"Smite","secondsUntilReady":null}""");
        var ward = KnowledgeRow(participant.Id, lastKnownAt, KnowledgeSubjects.EnemyWardNearby, KnowledgeState.Unknown,
            """{"nearbyWardCount":1}""");
        var junglerUnknown = KnowledgeRow(participant.Id, unknownAt, KnowledgeSubjects.EnemyJunglerPosition, KnowledgeState.Unknown,
            """{"region":null,"lastSeenTimestamp":null,"secondsAgo":null}""");
        var frameRowBeforeNotMaterialized = KnowledgeRow(participant.Id, 840_000, KnowledgeSubjects.EnemyJunglerPosition, KnowledgeState.Observed,
            """{"region":"RIVER","lastSeenTimestamp":840000,"secondsAgo":0}""");
        await new PlayerKnowledgeStateRepository(seedContext).AddRangeAsync([jungler, flash, smite, ward, junglerUnknown, frameRowBeforeNotMaterialized]);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetDecisions(match.Id, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsAssignableFrom<IEnumerable<DecisionPointResponse>>(okResult.Value).ToList();
        Assert.Equal([unknownAt, notMaterializedAt, lastKnownAt], response.Select(d => d.TimestampMs));

        var unknownSnapshot = response[0].KnowledgeSnapshot;
        Assert.True(unknownSnapshot.IsAvailable);
        Assert.Equal(unknownAt, unknownSnapshot.TimestampMs);
        var unknownJungler = Assert.IsType<EnemyJunglerKnowledgeResponse>(unknownSnapshot.EnemyJungler);
        Assert.Equal(junglerUnknown.Id, unknownJungler.ObservationId);
        Assert.Equal("Unknown", unknownJungler.State);
        Assert.Equal("Vision", unknownJungler.Source);
        Assert.Equal(1.0m, unknownJungler.Confidence);
        Assert.Null(unknownJungler.LastSeenTimestampMs);
        Assert.Null(unknownJungler.LastSeenRegion);
        Assert.Null(unknownJungler.SecondsSinceLastSeen);
        Assert.Equal(["Unknown"], unknownSnapshot.Observations.Select(o => o.State));

        // A frame row 60s earlier exists, but it is never carried forward to the decision.
        var notMaterialized = response[1].KnowledgeSnapshot;
        Assert.False(notMaterialized.IsAvailable);
        Assert.Equal(KnowledgeSnapshot.NoKnowledgeStatesPersisted, notMaterialized.UnavailableReason);
        Assert.Null(notMaterialized.EnemyJungler);
        Assert.Empty(notMaterialized.EnemySummonerSpells);
        Assert.Empty(notMaterialized.Observations);

        var lastKnown = response[2].KnowledgeSnapshot;
        Assert.True(lastKnown.IsAvailable);
        Assert.Null(lastKnown.UnavailableReason);
        var lastKnownJungler = Assert.IsType<EnemyJunglerKnowledgeResponse>(lastKnown.EnemyJungler);
        Assert.Equal(jungler.Id, lastKnownJungler.ObservationId);
        Assert.Equal("LastKnown", lastKnownJungler.State);
        Assert.Equal(1_200_000, lastKnownJungler.LastSeenTimestampMs);
        Assert.Equal("TOP_LANE", lastKnownJungler.LastSeenRegion);
        Assert.Equal(18, lastKnownJungler.SecondsSinceLastSeen);
        Assert.Equal(
            [(flash.Id, "Flash", "Unknown", (int?)null), (smite.Id, "Smite", "Unknown", (int?)null)],
            lastKnown.EnemySummonerSpells.Select(s => (s.ObservationId, s.Spell, s.State, s.SecondsUntilReady)));
        Assert.Equal(
            [jungler.Id, ward.Id, flash.Id, smite.Id],
            lastKnown.Observations.Select(o => o.Id));
        Assert.All(lastKnown.Observations, o =>
        {
            Assert.Equal("Vision", o.Source);
            Assert.Equal(1.0m, o.Confidence);
        });
    }

    [Fact]
    public async Task GetInsights_NoInsightsYet_ReturnsEmptyList()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (player, _, match, _) = await SeedOwnedMatchAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetInsights(match.Id, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsAssignableFrom<IEnumerable<InsightResponse>>(okResult.Value);
        Assert.Empty(response);
    }

    [Fact]
    public async Task GetMatches_MissingPlayerIdHeader_ReturnsUnauthorized()
    {
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, Guid.CreateVersion7());
        TestAuthentication.ClearCallerPlayerId(controller.HttpContext);

        var result = await controller.GetMatches(CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }
}
