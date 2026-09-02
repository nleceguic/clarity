using Clarity.Api.Controllers;
using Clarity.Contracts.Champions;
using Clarity.Domain.Entities;
using Clarity.Domain.ValueObjects;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Clarity.Api.IntegrationTests.Controllers;

[Collection(PostgresCollection.Name)]
public sealed class ChampionsControllerTests(PostgresFixture fixture)
{
    private static ChampionsController BuildController(Persistence.ClarityDbContext dbContext, Guid callerPlayerId)
    {
        var controller = new ChampionsController(
            new ChampionRecommendationRepository(dbContext),
            new ChampionProfileRepository(dbContext),
            new PatternRepository(dbContext))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        TestAuthentication.SetCallerPlayerId(controller.HttpContext, callerPlayerId);
        return controller;
    }

    [Fact]
    public async Task GetRecommendations_NoPlayerProfileYet_ReturnsEmptyList()
    {
        await using var seedContext = fixture.CreateDbContext();
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Champions Test Player", Email = $"champions-test-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        seedContext.Players.Add(player);
        await seedContext.SaveChangesAsync();

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetRecommendations(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsAssignableFrom<IEnumerable<ChampionRecommendationResponse>>(okResult.Value);
        Assert.Empty(response);
    }

    [Fact]
    public async Task GetRecommendations_WithAPersistedRecommendation_ReturnsItMappedWithTheChampionName()
    {
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Champions Test Player With Rec", Email = $"champions-test-with-rec-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var playerProfile = new PlayerProfile { Id = Guid.CreateVersion7(), PlayerId = player.Id, LastUpdatedAtUtc = DateTimeOffset.UtcNow };
        var championProfile = new ChampionProfile
        {
            Id = Guid.CreateVersion7(),
            // Deliberately not a real ChampionReferenceData entry (e.g. Lee Sin/"14.1") — that reference
            // data is seeded into this same table at API startup (Program.cs), and (ChampionId,
            // PatchVersion) is unique, so a real id/patch pair here would collide with it.
            ChampionId = 999_964,
            ChampionName = "Lee Sin",
            PatchVersion = "test-fixture-patch",
            MechanicalDifficulty = 0.9m,
            MacroComplexity = 0.75m,
            SkillshotDependency = 0.85m,
            ComboComplexity = 0.8m,
            TeamDependency = 0.25m,
            ScalingCurve = 0.2m,
            SnowballPotential = 0.9m,
            MetaStrength = 0.6m,
            LastReviewedAtUtc = DateTimeOffset.UtcNow,
        };
        var recommendation = new ChampionRecommendation
        {
            Id = Guid.CreateVersion7(),
            PlayerProfileId = playerProfile.Id,
            ChampionProfileId = championProfile.Id,
            Bucket = ChampionFitBucket.BestFit,
            FitScore = 0.9m,
            MetaStrengthScore = 0.6m,
            Reason = "Test reason",
            EngineVersion = new EngineVersion(1, 0, 0),
            GeneratedAtUtc = DateTimeOffset.UtcNow,
        };

        await using (var seedContext = fixture.CreateDbContext())
        {
            seedContext.Players.Add(player);
            seedContext.PlayerProfiles.Add(playerProfile);
            seedContext.ChampionProfiles.Add(championProfile);
            seedContext.ChampionRecommendations.Add(recommendation);
            await seedContext.SaveChangesAsync();
        }

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetRecommendations(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsAssignableFrom<IEnumerable<ChampionRecommendationResponse>>(okResult.Value).ToList();
        var single = Assert.Single(response);
        Assert.Equal("Lee Sin", single.ChampionName);
        Assert.Equal("BestFit", single.Bucket);
        Assert.Equal(0.9m, single.FitScore);
        Assert.Equal(1.0m, single.FitScoreConfidence);
        Assert.Equal(0.6m, single.MetaStrengthScore);
    }

    [Fact]
    public async Task GetRecommendations_MissingPlayerIdHeader_ReturnsUnauthorized()
    {
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, Guid.CreateVersion7());
        TestAuthentication.ClearCallerPlayerId(controller.HttpContext);

        var result = await controller.GetRecommendations(CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }
}
