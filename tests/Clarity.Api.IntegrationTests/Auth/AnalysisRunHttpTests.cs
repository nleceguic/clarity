using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Clarity.Contracts.Analysis;
using Clarity.Contracts.Auth;
using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Clarity.Api.IntegrationTests.Auth;

/// <summary>
/// The sync contract through the real host: 202 with a Location header, a job actually written to
/// Hangfire's Postgres storage (the API runs no Hangfire server, so it stays queued), and the
/// Location readable by its owner only.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class AnalysisRunHttpTests(PostgresFixture fixture)
{
    private HttpClient CreateClient() => new ClarityWebAppFactory(fixture.ConnectionString).CreateClient();

    private static async Task<AuthResponse> RegisterAndLoginAsync(HttpClient client, string label)
    {
        var email = $"analysis-run-{label}-{Guid.NewGuid()}@test.clarity.dev";
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(label, email, "correct-horse-battery-staple"));
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "correct-horse-battery-staple"));
        return (await loginResponse.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private static void AuthorizeAs(HttpClient client, AuthResponse auth) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

    private async Task<Guid> SeedAccountAsync(Guid playerId)
    {
        await using var dbContext = fixture.CreateDbContext();
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = playerId,
            Puuid = Guid.CreateVersion7().ToString(),
            RiotGameName = "Async Ingest Test",
            RiotTagLine = "EUW",
            Region = "euw1",
            IsVerified = true,
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        };
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync();
        return account.Id;
    }

    [Fact]
    public async Task Ingest_Returns202WithLocation_EnqueuesTheJob_AndOnlyTheOwnerCanReadIt()
    {
        using var client = CreateClient();
        var owner = await RegisterAndLoginAsync(client, "Owner");
        var other = await RegisterAndLoginAsync(client, "Other");
        var accountId = await SeedAccountAsync(owner.PlayerId);

        AuthorizeAs(client, owner);
        var response = await client.PostAsync($"/api/v1/accounts/{accountId}/ingest", content: null);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var run = (await response.Content.ReadFromJsonAsync<AnalysisRunResponse>())!;
        Assert.Equal($"/api/v1/analysis/{run.RunId}", response.Headers.Location?.OriginalString);
        Assert.Equal("Queued", run.Status);

        await using (var dbContext = fixture.CreateDbContext())
        {
            var queuedJobs = await dbContext.Database
                .SqlQuery<string>($"SELECT arguments::text AS \"Value\" FROM hangfire.job WHERE invocationdata::text LIKE '%IAnalysisRunJob%'")
                .ToListAsync();
            Assert.Contains(queuedJobs, arguments => arguments.Contains(run.RunId.ToString()));
        }

        var ownerRead = await client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, ownerRead.StatusCode);
        Assert.Equal(run.RunId, (await ownerRead.Content.ReadFromJsonAsync<AnalysisRunResponse>())!.RunId);

        AuthorizeAs(client, other);
        var otherRead = await client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, otherRead.StatusCode);
    }
}
