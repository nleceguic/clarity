using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Clarity.Contracts.Auth;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Xunit;

namespace Clarity.Api.IntegrationTests.Auth;

/// <summary>
/// The most important tests in Phase 18 (per its plan's Testing section): proves that a real,
/// validly-signed JWT for Player B cannot reach Player A's data, end-to-end through
/// [Authorize] and the real claims pipeline. The per-controller-direct-instantiation tests
/// elsewhere in this project already prove the ownership *logic*; this proves the *plumbing*
/// delivering the claim is correct.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class CrossPlayerOwnershipTests(PostgresFixture fixture)
{
    private HttpClient CreateClient() => new ClarityWebAppFactory(fixture.ConnectionString).CreateClient();

    private static async Task<AuthResponse> RegisterAndLoginAsync(HttpClient client, string label)
    {
        var email = $"ownership-{label}-{Guid.NewGuid()}@test.clarity.dev";
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(label, email, "correct-horse-battery-staple"));
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "correct-horse-battery-staple"));
        return (await loginResponse.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private static void AuthorizeAs(HttpClient client, AuthResponse auth) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

    private async Task<(Account Account, Match Match)> SeedOwnedMatchAsync(Guid playerId)
    {
        await using var dbContext = fixture.CreateDbContext();
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = playerId,
            Puuid = Guid.CreateVersion7().ToString(),
            RiotGameName = "Ownership Test",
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

        dbContext.Accounts.Add(account);
        dbContext.Matches.Add(match);
        dbContext.Participants.Add(participant);
        await dbContext.SaveChangesAsync();

        return (account, match);
    }

    [Fact]
    public async Task PlayerB_WithAValidToken_CannotReadPlayerAsMatch()
    {
        using var client = CreateClient();
        var playerA = await RegisterAndLoginAsync(client, "PlayerA");
        var playerB = await RegisterAndLoginAsync(client, "PlayerB");
        var (_, match) = await SeedOwnedMatchAsync(playerA.PlayerId);

        AuthorizeAs(client, playerB);
        var response = await client.GetAsync($"/api/v1/matches/{match.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PlayerB_WithAValidToken_DoesNotSeePlayerAsMatchInTheirOwnList()
    {
        using var client = CreateClient();
        var playerA = await RegisterAndLoginAsync(client, "PlayerA");
        var playerB = await RegisterAndLoginAsync(client, "PlayerB");
        await SeedOwnedMatchAsync(playerA.PlayerId);

        AuthorizeAs(client, playerB);
        var response = await client.GetAsync("/api/v1/matches");

        response.EnsureSuccessStatusCode();
        var matches = await response.Content.ReadFromJsonAsync<List<Clarity.Contracts.Matches.MatchSummaryResponse>>();
        Assert.Empty(matches!);
    }

    [Fact]
    public async Task PlayerB_WithAValidToken_CannotIngestPlayerAsAccount()
    {
        using var client = CreateClient();
        var playerA = await RegisterAndLoginAsync(client, "PlayerA");
        var playerB = await RegisterAndLoginAsync(client, "PlayerB");
        var (account, _) = await SeedOwnedMatchAsync(playerA.PlayerId);

        AuthorizeAs(client, playerB);
        var response = await client.PostAsync($"/api/v1/accounts/{account.Id}/ingest", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
