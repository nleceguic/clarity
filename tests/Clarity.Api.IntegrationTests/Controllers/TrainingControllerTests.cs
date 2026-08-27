using Clarity.Api.Controllers;
using Clarity.Contracts.Training;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Clarity.Api.IntegrationTests.Controllers;

[Collection(PostgresCollection.Name)]
public sealed class TrainingControllerTests(PostgresFixture fixture)
{
    private static TrainingController BuildController(Persistence.ClarityDbContext dbContext, Guid callerPlayerId)
    {
        var controller = new TrainingController(
            new TrainingGoalRepository(dbContext),
            new PreventionRuleRepository(dbContext),
            new PatternRepository(dbContext))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        TestAuthentication.SetCallerPlayerId(controller.HttpContext, callerPlayerId);
        return controller;
    }

    private static async Task<(Player Player, PlayerProfile Profile, Pattern Pattern, PreventionRule Rule)> SeedPatternAndRuleAsync(
        Persistence.ClarityDbContext dbContext)
    {
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Training Test Player", Email = $"training-test-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var profile = new PlayerProfile { Id = Guid.CreateVersion7(), PlayerId = player.Id, LastUpdatedAtUtc = DateTimeOffset.UtcNow };
        var pattern = new Pattern { Id = Guid.CreateVersion7(), PlayerProfileId = profile.Id, TaxonomyCode = ErrorTaxonomyCode.GankError };
        var rule = new PreventionRule
        {
            Id = Guid.CreateVersion7(),
            PatternId = pattern.Id,
            Description = "Before ganking:\n1. Check wave state\nGoal: reduce low-value ganks below 0.5/game.",
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };

        dbContext.Players.Add(player);
        dbContext.PlayerProfiles.Add(profile);
        dbContext.Patterns.Add(pattern);
        dbContext.PreventionRules.Add(rule);
        await dbContext.SaveChangesAsync();

        return (player, profile, pattern, rule);
    }

    [Fact]
    public async Task GetCurrent_NoGoalsYet_ReturnsEmptyList()
    {
        await using var seedContext = fixture.CreateDbContext();
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "No Goals Player", Email = $"training-test-no-goals-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        seedContext.Players.Add(player);
        await seedContext.SaveChangesAsync();

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetCurrent(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsAssignableFrom<IEnumerable<TrainingGoalResponse>>(okResult.Value);
        Assert.Empty(response);
    }

    [Fact]
    public async Task CreateGoal_RuleDoesNotExist_ReturnsNotFound()
    {
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, Guid.CreateVersion7());

        var result = await controller.CreateGoal(new CreateTrainingGoalRequest(Guid.CreateVersion7()), CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
    }

    [Fact]
    public async Task CreateGoal_RuleBelongsToADifferentPlayersPattern_ReturnsForbidden()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (_, _, _, rule) = await SeedPatternAndRuleAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, Guid.CreateVersion7()); // a different, unrelated player

        var result = await controller.CreateGoal(new CreateTrainingGoalRequest(rule.Id), CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public async Task CreateGoal_ValidRuleOwnedByCaller_CreatesAndReturnsTheGoal()
    {
        await using var seedContext = fixture.CreateDbContext();
        var (player, _, _, rule) = await SeedPatternAndRuleAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.CreateGoal(new CreateTrainingGoalRequest(rule.Id), CancellationToken.None);

        var createdResult = Assert.IsType<CreatedAtActionResult>(result);
        var response = Assert.IsType<TrainingGoalResponse>(createdResult.Value);
        Assert.False(response.IsAchieved);
        Assert.Contains("Goal: reduce low-value ganks below 0.5/game.", response.TargetMetricDescription);
        Assert.NotNull(response.CurrentPatternSnapshot);
        Assert.Equal("GankError", response.CurrentPatternSnapshot!.TaxonomyCode);

        await using var verifyContext = fixture.CreateDbContext();
        var goals = await new TrainingGoalRepository(verifyContext).GetByPlayerIdAsync(player.Id, CancellationToken.None);
        Assert.Single(goals);
    }

    [Fact]
    public async Task GetCurrent_MissingPlayerIdHeader_ReturnsUnauthorized()
    {
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, Guid.CreateVersion7());
        TestAuthentication.ClearCallerPlayerId(controller.HttpContext);

        var result = await controller.GetCurrent(CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }
}
