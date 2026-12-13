using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Api.Services;
using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;
using Xunit;

namespace Clarity.Api.IntegrationTests.Services;

/// <summary>
/// Covers <see cref="PlayerProfileCalculator"/>'s guard clauses against a real Postgres schema. The
/// full real-data path (raw match JSON → reconstructed timeline → decision points → PlayerProfile) is
/// exercised in practice via <see cref="Controllers.AccountsControllerTests"/>'s ingest flow with a
/// stub, and was verified end-to-end manually against real ingested match data — a from-scratch
/// realistic <c>MatchDto</c>/timeline JSON fixture for this specific test is a disclosed gap, not an
/// oversight (see PR notes).
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class PlayerProfileCalculatorTests(PostgresFixture fixture)
{
    private static IPlayerProfileCalculator BuildCalculator(Persistence.ClarityDbContext dbContext) =>
        new PlayerProfileCalculator(
            dbContext,
            new MatchRepository(dbContext),
            new ParticipantRepository(dbContext),
            new ReconstructedTimelineRepository(dbContext),
            new DecisionPointRepository(dbContext),
            new PlayerProfileRepository(dbContext),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PlayerProfileCalculator>.Instance);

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
