using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Persistence.Repositories;
using Xunit;

namespace Clarity.Api.IntegrationTests.Repositories;

[Collection(PostgresCollection.Name)]
public sealed class ParticipantRepositoryTests(PostgresFixture fixture)
{
    [Fact]
    public async Task AddAsync_Then_GetByIdAsync_ReturnsTheStoredParticipant()
    {
        await using var dbContext = fixture.CreateDbContext();
        var (match, account) = await SeedMatchAndAccountAsync(dbContext);
        var repository = new ParticipantRepository(dbContext);

        var participant = new Participant
        {
            Id = Guid.CreateVersion7(),
            MatchId = match.Id,
            AccountId = account.Id,
            Puuid = account.Puuid,
            ChampionId = 60,
            ChampionName = "Elise",
            TeamId = 100,
            Role = Role.Jungle,
            Win = true,
        };

        await repository.AddAsync(participant);

        var retrieved = await repository.GetByIdAsync(participant.Id);

        Assert.NotNull(retrieved);
        Assert.Equal(participant.MatchId, retrieved.MatchId);
        Assert.Equal(participant.ChampionId, retrieved.ChampionId);
        Assert.Equal(Role.Jungle, retrieved.Role);
        Assert.True(retrieved.Win);
    }

    [Fact]
    public async Task GetByMatchIdAsync_ReturnsAllParticipantsForThatMatch()
    {
        await using var dbContext = fixture.CreateDbContext();
        var (match, account) = await SeedMatchAndAccountAsync(dbContext);
        var repository = new ParticipantRepository(dbContext);

        await repository.AddAsync(new Participant
        {
            Id = Guid.CreateVersion7(),
            MatchId = match.Id,
            AccountId = account.Id,
            Puuid = account.Puuid,
            ChampionId = 60,
            ChampionName = "Elise",
            TeamId = 100,
            Role = Role.Jungle,
            Win = true,
        });

        var results = await repository.GetByMatchIdAsync(match.Id);

        Assert.Single(results);
        Assert.Equal(match.Id, results[0].MatchId);
    }

    private static async Task<(Match Match, Account Account)> SeedMatchAndAccountAsync(Persistence.ClarityDbContext dbContext)
    {
        var player = new Player
        {
            Id = Guid.CreateVersion7(),
            DisplayName = "TestPlayer",
            Email = $"participant-repo-test-{Guid.NewGuid()}@test.clarity.dev",
            PasswordHash = "test-hash",
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Puuid = Guid.CreateVersion7().ToString(),
            RiotGameName = "TestPlayer",
            RiotTagLine = "NA1",
            Region = "NA1",
            IsVerified = true,
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        };
        var match = new Match
        {
            Id = Guid.CreateVersion7(),
            RiotMatchId = $"NA1_{Guid.CreateVersion7()}",
            GameVersion = "15.16.1",
            QueueId = 420,
            GameStartUtc = DateTimeOffset.UtcNow,
            DurationSeconds = 1800,
        };

        dbContext.Players.Add(player);
        dbContext.Accounts.Add(account);
        dbContext.Matches.Add(match);
        await dbContext.SaveChangesAsync();

        return (match, account);
    }
}
