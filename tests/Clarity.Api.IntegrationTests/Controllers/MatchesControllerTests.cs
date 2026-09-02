using Clarity.Api.Controllers;
using Clarity.Contracts.Matches;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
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
            new InsightRepository(dbContext))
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
