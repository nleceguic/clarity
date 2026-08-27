using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;
using Xunit;

namespace Clarity.Api.IntegrationTests.Repositories;

[Collection(PostgresCollection.Name)]
public sealed class AccountRepositoryTests(PostgresFixture fixture)
{
    private static Account NewAccount(Guid playerId, string puuid, string region = "euw1") => new()
    {
        Id = Guid.CreateVersion7(),
        PlayerId = playerId,
        Puuid = puuid,
        RiotGameName = "Faded Sky",
        RiotTagLine = "EUW",
        Region = region,
        IsVerified = true,
        LinkedAtUtc = DateTimeOffset.UtcNow,
        SummonerLevel = 250,
    };

    private async Task<Guid> CreatePlayerAsync()
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player
        {
            Id = Guid.CreateVersion7(),
            DisplayName = "Test Player",
            Email = $"account-repo-test-{Guid.NewGuid()}@test.clarity.dev",
            PasswordHash = "test-hash",
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
        dbContext.Players.Add(player);
        await dbContext.SaveChangesAsync();
        return player.Id;
    }

    [Fact]
    public async Task AddAsync_Then_GetByPuuidAsync_ReturnsTheStoredAccount()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var repository = new AccountRepository(dbContext);
        var puuid = $"puuid-{Guid.CreateVersion7()}";

        await repository.AddAsync(NewAccount(playerId, puuid));

        var retrieved = await repository.GetByPuuidAsync(puuid);

        Assert.NotNull(retrieved);
        Assert.Equal(playerId, retrieved.PlayerId);
        Assert.Equal(250, retrieved.SummonerLevel);
    }

    [Fact]
    public async Task GetByPlayerAndRegionAsync_ReturnsTheMatchingAccount()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var repository = new AccountRepository(dbContext);
        var puuid = $"puuid-{Guid.CreateVersion7()}";

        await repository.AddAsync(NewAccount(playerId, puuid, region: "na1"));

        var retrieved = await repository.GetByPlayerAndRegionAsync(playerId, "na1");

        Assert.NotNull(retrieved);
        Assert.Equal(puuid, retrieved.Puuid);
    }

    [Fact]
    public async Task UpdateAsync_PersistsChangesToSummonerLevelAndRank()
    {
        var playerId = await CreatePlayerAsync();
        var puuid = $"puuid-{Guid.CreateVersion7()}";

        await using (var dbContext = fixture.CreateDbContext())
        {
            await new AccountRepository(dbContext).AddAsync(NewAccount(playerId, puuid));
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            var repository = new AccountRepository(dbContext);
            var account = await repository.GetByPuuidAsync(puuid);
            Assert.NotNull(account);

            account.SummonerLevel = 300;
            account.CurrentRankTier = "GOLD";
            account.CurrentRankDivision = "II";
            account.CurrentRankLeaguePoints = 42;

            await repository.UpdateAsync(account);
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            var retrieved = await new AccountRepository(dbContext).GetByPuuidAsync(puuid);
            Assert.NotNull(retrieved);
            Assert.Equal(300, retrieved.SummonerLevel);
            Assert.Equal("GOLD", retrieved.CurrentRankTier);
            Assert.Equal("II", retrieved.CurrentRankDivision);
            Assert.Equal(42, retrieved.CurrentRankLeaguePoints);
        }
    }
}
