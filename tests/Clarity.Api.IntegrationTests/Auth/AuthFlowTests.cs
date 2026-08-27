using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Clarity.Contracts.Auth;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Clarity.Api.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public sealed class AuthFlowTests(PostgresFixture fixture)
{
    private static string UniqueEmail() => $"auth-flow-{Guid.NewGuid()}@test.clarity.dev";

    private HttpClient CreateClient() => new ClarityWebAppFactory(fixture.ConnectionString).CreateClient();

    [Fact]
    public async Task Register_ThenLogin_ThenAccessProtectedResource_Succeeds()
    {
        using var client = CreateClient();
        var email = UniqueEmail();

        var registerResponse = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Auth Flow Player", email, "correct-horse-battery-staple"));
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(email, "correct-horse-battery-staple"));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        var protectedResponse = await client.GetAsync("/api/v1/matches");
        Assert.Equal(HttpStatusCode.OK, protectedResponse.StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        using var client = CreateClient();
        var email = UniqueEmail();

        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("First", email, "correct-horse-battery-staple"));
        var secondResponse = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Second", email, "another-password-1"));

        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsUnauthorized()
    {
        using var client = CreateClient();
        var email = UniqueEmail();
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Player", email, "correct-horse-battery-staple"));

        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "wrong-password"));

        Assert.Equal(HttpStatusCode.Unauthorized, loginResponse.StatusCode);
    }

    [Fact]
    public async Task ProtectedResource_NoToken_ReturnsUnauthorized()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/api/v1/matches");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedResource_MalformedToken_ReturnsUnauthorized()
    {
        using var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-jwt");

        var response = await client.GetAsync("/api/v1/matches");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedResource_ExpiredToken_ReturnsUnauthorized()
    {
        using var client = CreateClient();
        var expiredToken = SignToken(Guid.NewGuid(), expires: DateTime.UtcNow.AddMinutes(-1));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expiredToken);

        var response = await client.GetAsync("/api/v1/matches");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_RotatesToken_OldRefreshTokenCannotBeReused()
    {
        using var client = CreateClient();
        var email = UniqueEmail();
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Player", email, "correct-horse-battery-staple"));
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "correct-horse-battery-staple"));
        var original = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();

        var firstRefreshResponse = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(original!.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, firstRefreshResponse.StatusCode);
        var rotated = await firstRefreshResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotEqual(original.RefreshToken, rotated!.RefreshToken);

        var newAccessResponse = await client.SendAsync(AuthenticatedGet("/api/v1/matches", rotated.AccessToken));
        Assert.Equal(HttpStatusCode.OK, newAccessResponse.StatusCode);

        var reuseResponse = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(original.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResponse.StatusCode);
    }

    [Fact]
    public async Task Refresh_UnknownToken_ReturnsUnauthorized()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest("not-a-real-refresh-token"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_ThenRefresh_ReturnsUnauthorized()
    {
        using var client = CreateClient();
        var email = UniqueEmail();
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Player", email, "correct-horse-battery-staple"));
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "correct-horse-battery-staple"));
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();

        var logoutResponse = await client.PostAsJsonAsync("/api/v1/auth/logout", new LogoutRequest(auth!.RefreshToken));
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        var refreshResponse = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(auth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }

    private static HttpRequestMessage AuthenticatedGet(string path, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    /// <summary>Hand-signs a token with the same key/issuer/audience <see cref="ClarityWebAppFactory"/> configures the real host with, so the real JwtBearer middleware validates its signature but rejects it purely on <paramref name="expires"/>.</summary>
    private static string SignToken(Guid playerId, DateTime expires)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ClarityWebAppFactory.TestJwtSigningKey));
        var token = new JwtSecurityToken(
            issuer: "Clarity",
            audience: "ClarityClients",
            claims: [new Claim(JwtRegisteredClaimNames.Sub, playerId.ToString())],
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
