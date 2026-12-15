using Clarity.Domain.Entities;
using Clarity.Domain.Enums;

namespace Clarity.Api.IntegrationTests;

/// <summary>
/// Seeds the Phase 9a decision fixture (<c>Fixtures/Decisions</c>) as an ingested, not yet analyzed
/// match: a player, a linked account, the match with its raw JSON, and the observer's participant row.
/// The fixture's observer puuid is rewritten so each call seeds a distinct account, and its mid-lane
/// teammate's puuid (participant 2, not linked to any account) becomes <see cref="TeammatePuuid"/>.
/// Also linked into Clarity.Worker.IntegrationTests.
/// </summary>
public static class FixtureMatchSeeder
{
    private const string FixturePuuid = "puuid-d1";
    private const string FixtureTeammatePuuid = "puuid-d2";

    public static string TeammatePuuid(Participant observer) => observer.Puuid + "-teammate";

    private static string LoadFixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Decisions", name));

    public static async Task<(Player Player, Match Match, Participant Participant)> SeedAsync(PostgresFixture fixture)
    {
        // The fixture's observer puuid is rewritten so each test seeds a distinct account.
        var puuid = $"fixture-{Guid.CreateVersion7()}";
        var teammatePuuid = puuid + "-teammate";
        var matchJson = LoadFixture("match.json")
            .Replace(FixturePuuid, puuid, StringComparison.Ordinal)
            .Replace(FixtureTeammatePuuid, teammatePuuid, StringComparison.Ordinal);
        var timelineJson = LoadFixture("timeline.json")
            .Replace(FixturePuuid, puuid, StringComparison.Ordinal)
            .Replace(FixtureTeammatePuuid, teammatePuuid, StringComparison.Ordinal);

        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Fixture Match Test", Email = $"fixture-match-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Puuid = puuid,
            RiotGameName = "Fixture Match Test",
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

        await using var seedContext = fixture.CreateDbContext();
        seedContext.Players.Add(player);
        seedContext.Accounts.Add(account);
        seedContext.Matches.Add(match);
        seedContext.Entry(match).Property("RawMatchJson").CurrentValue = matchJson;
        seedContext.Entry(match).Property("RawTimelineJson").CurrentValue = timelineJson;
        seedContext.Participants.Add(participant);
        await seedContext.SaveChangesAsync();

        return (player, match, participant);
    }
}
