using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Clarity.Contracts.Auth;
using Xunit;

namespace Clarity.Api.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public sealed class RateLimitingTests(PostgresFixture fixture)
{
    /// <summary>Matches the default <c>RateLimiting:PermitLimit</c> in appsettings.json — exceeding it (rather than overriding it to a smaller test-only value) avoids mutating the same process-wide config a concurrent <see cref="ClarityWebAppFactory"/>-based test could be relying on.</summary>
    private const int DefaultPermitLimit = 100;

    [Fact]
    public async Task ExceedingThePerPlayerLimit_Returns429()
    {
        using var client = new ClarityWebAppFactory(fixture.ConnectionString).CreateClient();
        var email = $"rate-limit-{Guid.NewGuid()}@test.clarity.dev";
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Rate Limit Player", email, "correct-horse-battery-staple"));
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "correct-horse-battery-staple"));
        var auth = (await loginResponse.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        HttpStatusCode? lastStatus = null;
        for (var i = 0; i < DefaultPermitLimit + 1; i++)
        {
            var response = await client.GetAsync("/api/v1/matches");
            lastStatus = response.StatusCode;
            if (lastStatus == HttpStatusCode.TooManyRequests)
            {
                break;
            }
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, lastStatus);
    }
}
