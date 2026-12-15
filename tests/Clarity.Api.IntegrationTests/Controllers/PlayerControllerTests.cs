using Clarity.Analysis.Patterns;
using Clarity.Api.Controllers;
using Clarity.Contracts.Player;
using Clarity.Contracts.Training;
using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Clarity.Api.IntegrationTests.Controllers;

[Collection(PostgresCollection.Name)]
public sealed class PlayerControllerTests(PostgresFixture fixture)
{
    private static PlayerController BuildController(Persistence.ClarityDbContext dbContext, Guid callerPlayerId)
    {
        var controller = new PlayerController(
            new PlayerProfileRepository(dbContext),
            new PatternRepository(dbContext),
            new RootCauseRepository(dbContext),
            new PreventionRuleRepository(dbContext),
            new TrainingGoalRepository(dbContext),
            new PatternEngine(),
            new PlayerRepository(dbContext))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        TestAuthentication.SetCallerPlayerId(controller.HttpContext, callerPlayerId);
        return controller;
    }

    private static async Task<Player> SeedPlayerAsync(Persistence.ClarityDbContext dbContext)
    {
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Player Controller Test Player", Email = $"player-controller-test-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        dbContext.Players.Add(player);
        await dbContext.SaveChangesAsync();
        return player;
    }

    [Fact]
    public async Task GetProfile_NoProfileExistsYet_ReturnsExplicitUnavailableShape()
    {
        await using var seedContext = fixture.CreateDbContext();
        var player = await SeedPlayerAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetProfile(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PlayerProfileResponse>(okResult.Value);
        Assert.False(response.IsAvailable);
        Assert.Null(response.WinRate);
    }

    [Fact]
    public async Task GetProfile_ProfileExists_ReturnsItsData()
    {
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Player With Profile", Email = $"player-controller-test-with-profile-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        await using (var seedContext = fixture.CreateDbContext())
        {
            seedContext.Players.Add(player);
            seedContext.PlayerProfiles.Add(new PlayerProfile
            {
                Id = Guid.CreateVersion7(),
                PlayerId = player.Id,
                WinRate = 0.55m,
                AverageKda = 3.2m,
                LastUpdatedAtUtc = DateTimeOffset.UtcNow,
            });
            await seedContext.SaveChangesAsync();
        }

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetProfile(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PlayerProfileResponse>(okResult.Value);
        Assert.True(response.IsAvailable);
        Assert.Equal(0.55m, response.WinRate);
        Assert.Equal(3.2m, response.AverageKda);
    }

    [Fact]
    public async Task GetPatterns_NoProfileExistsYet_ReturnsExplicitUnavailableShape()
    {
        await using var seedContext = fixture.CreateDbContext();
        var player = await SeedPlayerAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetPatterns(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PatternsResponse>(okResult.Value);
        Assert.False(response.IsAvailable);
    }

    [Fact]
    public async Task GetPatterns_UpsertedPattern_ReturnsItsImpactWithItsConfidence()
    {
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Player With Pattern", Email = $"player-controller-test-pattern-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var profile = new PlayerProfile { Id = Guid.CreateVersion7(), PlayerId = player.Id, LastUpdatedAtUtc = DateTimeOffset.UtcNow };
        await using (var seedContext = fixture.CreateDbContext())
        {
            seedContext.Players.Add(player);
            seedContext.PlayerProfiles.Add(profile);
            await seedContext.SaveChangesAsync();
            var repository = new PatternRepository(seedContext);
            await repository.UpsertAsync(new Pattern { Id = Guid.CreateVersion7(), PlayerProfileId = profile.Id, TaxonomyCode = Domain.Enums.ErrorTaxonomyCode.GankError, Impact = 0.660m });
            await repository.UpsertAsync(new Pattern { Id = Guid.CreateVersion7(), PlayerProfileId = profile.Id, TaxonomyCode = Domain.Enums.ErrorTaxonomyCode.GankError, Impact = 1.000m, Confidence = 0.550m });
        }

        await using var dbContext = fixture.CreateDbContext();
        var result = await BuildController(dbContext, player.Id).GetPatterns(CancellationToken.None);

        var response = Assert.IsType<PatternsResponse>(Assert.IsType<OkObjectResult>(result).Value);
        var pattern = Assert.Single(response.Patterns!);
        Assert.Equal((1.000m, 0.550m), (pattern.Impact, pattern.Confidence));
    }

    [Fact]
    public async Task GetStrengths_NoStrengthRecordsYet_ReturnsInsufficientDataShape()
    {
        await using var seedContext = fixture.CreateDbContext();
        var player = await SeedPlayerAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetStrengths(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<StrengthsResponse>(okResult.Value);
        Assert.False(response.IsAvailable);
        Assert.Equal(0, response.GamesSampled);
        Assert.Equal(PatternEngine.DefaultMinimumSample, response.MinimumRequired);
    }

    [Fact]
    public async Task GetProgress_NoTrainingGoalsYet_ReturnsEmptyList()
    {
        await using var seedContext = fixture.CreateDbContext();
        var player = await SeedPlayerAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.GetProgress(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsAssignableFrom<IEnumerable<TrainingGoalResponse>>(okResult.Value);
        Assert.Empty(response);
    }

    [Fact]
    public async Task GetProfile_MissingPlayerIdHeader_ReturnsUnauthorized()
    {
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, Guid.CreateVersion7());
        TestAuthentication.ClearCallerPlayerId(controller.HttpContext);

        var result = await controller.GetProfile(CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task SetLocale_PersistsPreference_ReadableByRepositoryDirectly()
    {
        await using var seedContext = fixture.CreateDbContext();
        var player = await SeedPlayerAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        var result = await controller.SetLocale(new SetLocaleRequest("es"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        await using var readContext = fixture.CreateDbContext();
        var persisted = await new PlayerRepository(readContext).GetPreferredLocaleAsync(player.Id, CancellationToken.None);
        Assert.Equal("es", persisted);
    }

    [Fact]
    public async Task SetLocale_UnrecognizedValue_NormalizesToEnglish()
    {
        await using var seedContext = fixture.CreateDbContext();
        var player = await SeedPlayerAsync(seedContext);

        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(dbContext, player.Id);

        await controller.SetLocale(new SetLocaleRequest("fr"), CancellationToken.None);

        await using var readContext = fixture.CreateDbContext();
        var persisted = await new PlayerRepository(readContext).GetPreferredLocaleAsync(player.Id, CancellationToken.None);
        Assert.Equal("en", persisted);
    }
}
