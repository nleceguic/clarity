using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace ClarityAgent.Tests;

/// <summary>
/// Exercises the real HTTP request/response handling over an actual loopback socket (no mocked
/// HttpContext) -- only the file locator's backing directory and the launcher are test doubles,
/// since a real League client can't be part of an automated run.
/// </summary>
public sealed class ClarityAgentWebAppTests : IAsyncLifetime
{
    private readonly string _tempDirectory =
        Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ClarityAgentWebAppTests_" + Guid.NewGuid())).FullName;

    private readonly FakeReplayLauncher _launcher = new();
    private Microsoft.AspNetCore.Builder.WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        File.WriteAllText(Path.Combine(_tempDirectory, "NA1-555.rofl"), string.Empty);

        var locator = new ReplayFileLocator(_tempDirectory);
        _app = ClarityAgentWebApp.Build(locator, _launcher, "http://127.0.0.1:0");
        await _app.StartAsync();

        var addressesFeature = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
        var baseAddress = addressesFeature!.Addresses.First();
        _client = new HttpClient { BaseAddress = new Uri(baseAddress) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
        Directory.Delete(_tempDirectory, recursive: true);
    }

    [Fact]
    public async Task LocalReplays_ReturnsAvailability_ForRequestedMatchIds()
    {
        var response = await _client.GetFromJsonAsync<Dictionary<string, bool>>("/local-replays?matchIds=NA1_555,NA1_999");

        Assert.True(response!["NA1_555"]);
        Assert.False(response["NA1_999"]);
    }

    [Fact]
    public async Task LaunchReplay_ReturnsNotFound_WhenMatchIdHasNoLocalFile()
    {
        var response = await _client.GetAsync("/launch-replay?matchId=NA1_999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task LaunchReplay_ReturnsBadRequest_WhenMatchIdIsMissing()
    {
        var response = await _client.GetAsync("/launch-replay");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task LaunchReplay_InvokesLauncherWithTheMatchedFilePath_WhenMatchIdHasLocalFile()
    {
        var response = await _client.GetAsync("/launch-replay?matchId=NA1_555");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var launchedPath = Assert.Single(_launcher.LaunchedPaths);
        Assert.Equal(Path.Combine(_tempDirectory, "NA1-555.rofl"), launchedPath);
    }

    [Fact]
    public async Task LocalReplays_ReflectsAllowedLocalOrigin_InCorsHeader()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/local-replays?matchIds=NA1_555");
        request.Headers.Add("Origin", "http://localhost:3000");

        var response = await _client.SendAsync(request);

        Assert.Equal("http://localhost:3000", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task LocalReplays_DoesNotSetCorsHeader_ForNonLocalOrigin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/local-replays?matchIds=NA1_555");
        request.Headers.Add("Origin", "https://evil.example.com");

        var response = await _client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private sealed class FakeReplayLauncher : IReplayLauncher
    {
        public List<string> LaunchedPaths { get; } = [];

        public void Launch(string filePath) => LaunchedPaths.Add(filePath);
    }
}
