using Clarity.Api.IntegrationTests;
using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Profile;
using Xunit;

namespace Clarity.Worker.IntegrationTests.Profile;

/// <summary>
/// Covers <see cref="PlayerProfileCalculator"/>'s guard clauses against a real Postgres schema. The
/// full real-data path (raw match JSON → reconstructed timeline → decision points → PlayerProfile) is
/// exercised by <see cref="Jobs.AnalysisRunJobIntegrationTests"/> over the decision fixture match.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class PlayerProfileCalculatorTests(PostgresFixture fixture)
{
    private static IPlayerProfileCalculator BuildCalculator(Persistence.ClarityDbContext dbContext) =>
        WorkerTestServices.ProfileCalculator(dbContext);

    [Fact]
    public async Task RecomputeAsync_PlayerHasNoMatches_ReturnsFalseAndCreatesNoProfile()
    {
        var playerId = Guid.CreateVersion7();
        await using (var setupContext = fixture.CreateDbContext())
        {
            setupContext.Players.Add(new Player
            {
                Id = playerId,
                DisplayName = "Profile Calculator Test Player",
                Email = $"profile-calc-test-{Guid.NewGuid()}@test.clarity.dev",
                PasswordHash = "test-hash",
                CreatedAtUtc = DateTimeOffset.UtcNow,
            });
            await setupContext.SaveChangesAsync();
        }

        await using var dbContext = fixture.CreateDbContext();
        var calculator = BuildCalculator(dbContext);

        var result = await calculator.RecomputeAsync(playerId);

        Assert.False(result);
        Assert.Null(await new PlayerProfileRepository(dbContext).GetByPlayerIdAsync(playerId));
    }
}
