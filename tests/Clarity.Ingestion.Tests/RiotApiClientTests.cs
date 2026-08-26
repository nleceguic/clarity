using System.Net;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.RiotApi.Models.Events;
using Clarity.Ingestion.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace Clarity.Ingestion.Tests;

public sealed class RiotApiClientTests
{
    // Placeholder value only — never a real Riot key. Phase 4 validation greps stdout to confirm
    // this literal never appears in log output, proving the client doesn't log request headers.
    private const string TestApiKey = "TEST-API-KEY-PLACEHOLDER-DO-NOT-LOG";

    private static string LoadFixture(string fileName)
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));

    private static RiotApiClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new FixtureHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var factory = new SingleClientHttpClientFactory(httpClient);
        var options = Options.Create(new RiotApiOptions
        {
            ApiKey = TestApiKey,
            PlatformRegion = "euw1",
            ContinentalRegion = "europe",
        });
        return new RiotApiClient(factory, options);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json)
        => new(statusCode) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task GetAccountByRiotIdAsync_Success_DeserializesAndRoutesContinentally()
    {
        HttpRequestMessage? capturedRequest = null;
        var client = CreateClient(request =>
        {
            capturedRequest = request;
            return JsonResponse(HttpStatusCode.OK, LoadFixture("account_lookup.json"));
        });

        var result = await client.GetAccountByRiotIdAsync("Faded Sky", "NA1");

        var success = Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.AccountDto>.Success>(result);
        Assert.Equal("zX8dQeE4l3rK9wYtN2pV7sB1cF6hJ0mQ-uT5aG3iR8oL4nW9xC2vB7yD1kS6fH0e", success.Value.Puuid);
        Assert.Equal("Faded Sky", success.Value.GameName);
        Assert.Equal("NA1", success.Value.TagLine);

        Assert.NotNull(capturedRequest);
        Assert.Equal("europe.api.riotgames.com", capturedRequest!.RequestUri!.Host);
        Assert.Contains("/riot/account/v1/accounts/by-riot-id/Faded%20Sky/NA1", capturedRequest.RequestUri.PathAndQuery);
        Assert.Equal(TestApiKey, capturedRequest.Headers.GetValues("X-Riot-Token").Single());
    }

    [Fact]
    public async Task GetSummonerByPuuidAsync_RoutesToPlatformHost()
    {
        HttpRequestMessage? capturedRequest = null;
        var client = CreateClient(request =>
        {
            capturedRequest = request;
            return JsonResponse(HttpStatusCode.NotFound, LoadFixture("error_404.json"));
        });

        await client.GetSummonerByPuuidAsync("some-puuid");

        Assert.Equal("euw1.api.riotgames.com", capturedRequest!.RequestUri!.Host);
    }

    [Fact]
    public async Task GetSummonerByPuuidAsync_NotFound_ReturnsNotFoundResult()
    {
        var client = CreateClient(_ => JsonResponse(HttpStatusCode.NotFound, LoadFixture("error_404.json")));

        var result = await client.GetSummonerByPuuidAsync("missing-puuid");

        Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.SummonerDto>.NotFound>(result);
    }

    [Fact]
    public async Task GetSummonerByPuuidAsync_RateLimited_ReturnsRateLimitedResultWithRetryAfter()
    {
        var client = CreateClient(_ =>
        {
            var response = JsonResponse((HttpStatusCode)429, LoadFixture("error_429.json"));
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(2));
            return response;
        });

        var result = await client.GetSummonerByPuuidAsync("throttled-puuid");

        var rateLimited = Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.SummonerDto>.RateLimited>(result);
        Assert.Equal(TimeSpan.FromSeconds(2), rateLimited.RetryAfter);
    }

    [Fact]
    public async Task GetMatchByIdAsync_MalformedJson_ReturnsParseErrorWithoutThrowing()
    {
        var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, LoadFixture("match_malformed.json")));

        var result = await client.GetMatchByIdAsync("NA1_4901234567");

        Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.MatchDto>.ParseError>(result);
    }

    [Fact]
    public async Task GetMatchByIdAsync_Success_DeserializesFullMatchShape()
    {
        var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, LoadFixture("match_full.json")));

        var result = await client.GetMatchByIdAsync("NA1_4901234567");

        var success = Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.MatchDto>.Success>(result);
        var match = success.Value;

        Assert.Equal("NA1_4901234567", match.Metadata.MatchId);
        Assert.Equal(10, match.Metadata.Participants.Count);
        Assert.Equal(10, match.Info.Participants.Count);
        Assert.Equal(2, match.Info.Teams.Count);
        Assert.Equal(420, match.Info.QueueId);

        var zed = match.Info.Participants.Single(p => p.ParticipantId == 1);
        Assert.Equal("Zed", zed.ChampionName);
        Assert.Equal(9, zed.Kills);
        Assert.False(zed.Win);
        Assert.NotNull(zed.Challenges);
        Assert.Equal(5.0, zed.Challenges.Kda);
        Assert.Equal(2, zed.Perks.Styles.Count);
        Assert.Equal(5008, zed.Perks.StatPerks.Offense);

        var losingTeam = match.Info.Teams.Single(t => t.TeamId == 100);
        Assert.False(losingTeam.Win);
        Assert.Equal(2, losingTeam.Bans.Count);
        Assert.True(losingTeam.Objectives.Dragon.First);
        Assert.Equal(2, losingTeam.Objectives.Dragon.Kills);
        Assert.NotNull(losingTeam.Objectives.Horde);
        Assert.Equal(4, losingTeam.Objectives.Horde.Kills);

        var winningTeam = match.Info.Teams.Single(t => t.TeamId == 200);
        Assert.True(winningTeam.Win);
    }

    [Fact]
    public async Task GetMatchTimelineByIdAsync_Success_DeserializesEachKnownEventTypeAndFallsBackForUnknown()
    {
        var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, LoadFixture("timeline_full.json")));

        var result = await client.GetMatchTimelineByIdAsync("NA1_4901234567");

        var success = Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.MatchTimelineDto>.Success>(result);
        var timeline = success.Value;

        Assert.Equal(2, timeline.Info.Frames.Count);

        var firstFrameEvents = timeline.Info.Frames[0].Events;
        Assert.Equal(8, firstFrameEvents.Count);

        var kill = Assert.Single(firstFrameEvents.OfType<ChampionKillEventDto>());
        Assert.Equal(1, kill.KillerId);
        Assert.Equal(2, kill.VictimId);
        Assert.Equal([3], kill.AssistingParticipantIds);
        Assert.Equal(5100, kill.Position.X);
        Assert.Equal(8900, kill.Position.Y);

        var wardPlaced = Assert.Single(firstFrameEvents.OfType<WardPlacedEventDto>());
        Assert.Equal("YELLOW_TRINKET", wardPlaced.WardType);

        var wardKill = Assert.Single(firstFrameEvents.OfType<WardKillEventDto>());
        Assert.Equal("CONTROL_WARD", wardKill.WardType);

        var eliteMonster = Assert.Single(firstFrameEvents.OfType<EliteMonsterKillEventDto>());
        Assert.Equal("DRAGON", eliteMonster.MonsterType);
        Assert.Equal("FIRE_DRAGON", eliteMonster.MonsterSubType);
        Assert.Equal(9800, eliteMonster.Position.X);

        var buildingKill = Assert.Single(firstFrameEvents.OfType<BuildingKillEventDto>());
        Assert.Equal("OUTER_TURRET", buildingKill.TowerType);
        Assert.Equal(6968, buildingKill.Position.Y);

        var itemPurchased = Assert.Single(firstFrameEvents.OfType<ItemPurchasedEventDto>());
        Assert.Equal(3142, itemPurchased.ItemId);

        var skillLevelUp = Assert.Single(firstFrameEvents.OfType<SkillLevelUpEventDto>());
        Assert.Equal(2, skillLevelUp.SkillSlot);

        var levelUp = Assert.Single(firstFrameEvents.OfType<LevelUpEventDto>());
        Assert.Equal(6, levelUp.Level);

        var secondFrameEvents = timeline.Info.Frames[1].Events;
        var unknown = Assert.Single(secondFrameEvents.OfType<UnknownGameEventDto>());
        Assert.Equal("OBJECTIVE_BOUNTY_PRESTART", unknown.Type);
        Assert.True(unknown.RawProperties.ContainsKey("teamId"));

        var frame1Participant1 = timeline.Info.Frames[0].ParticipantFrames["1"];
        Assert.Equal(6, frame1Participant1.Level);
        Assert.Equal(5230, frame1Participant1.Position.X);
        Assert.Equal(24, frame1Participant1.GoldPerSecond);
        Assert.Equal(340, frame1Participant1.ChampionStats.MovementSpeed);
    }
}
