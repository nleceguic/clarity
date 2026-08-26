using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clarity.Ingestion.RiotApi.Json;
using Clarity.Ingestion.RiotApi.Models;
using Microsoft.Extensions.Options;

namespace Clarity.Ingestion.RiotApi;

public sealed class RiotApiClient : IRiotApiClient
{
    public const string HttpClientName = "RiotApi";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly RiotApiOptions _options;

    public RiotApiClient(IHttpClientFactory httpClientFactory, IOptions<RiotApiOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
    }

    public Task<RiotApiResult<AccountDto>> GetAccountByRiotIdAsync(
        string gameName, string tagLine, CancellationToken cancellationToken = default)
    {
        var uri = BuildContinentalUri(
            $"/riot/account/v1/accounts/by-riot-id/{Uri.EscapeDataString(gameName)}/{Uri.EscapeDataString(tagLine)}");
        return GetAsync<AccountDto>(uri, cancellationToken);
    }

    public Task<RiotApiResult<SummonerDto>> GetSummonerByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default)
    {
        var uri = BuildPlatformUri($"/lol/summoner/v4/summoners/by-puuid/{Uri.EscapeDataString(puuid)}");
        return GetAsync<SummonerDto>(uri, cancellationToken);
    }

    public Task<RiotApiResult<IReadOnlyList<LeagueEntryDto>>> GetLeagueEntriesByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default)
    {
        var uri = BuildPlatformUri($"/lol/league/v4/entries/by-puuid/{Uri.EscapeDataString(puuid)}");
        return GetAsync<IReadOnlyList<LeagueEntryDto>>(uri, cancellationToken);
    }

    public Task<RiotApiResult<IReadOnlyList<string>>> GetMatchIdsByPuuidAsync(
        string puuid, int count = 20, int start = 0, CancellationToken cancellationToken = default)
    {
        var uri = BuildContinentalUri(
            $"/lol/match/v5/matches/by-puuid/{Uri.EscapeDataString(puuid)}/ids?start={start}&count={count}");
        return GetAsync<IReadOnlyList<string>>(uri, cancellationToken);
    }

    public Task<RiotApiResult<MatchDto>> GetMatchByIdAsync(
        string matchId, CancellationToken cancellationToken = default)
    {
        var uri = BuildContinentalUri($"/lol/match/v5/matches/{Uri.EscapeDataString(matchId)}");
        return GetAsync<MatchDto>(uri, cancellationToken);
    }

    public Task<RiotApiResult<MatchTimelineDto>> GetMatchTimelineByIdAsync(
        string matchId, CancellationToken cancellationToken = default)
    {
        var uri = BuildContinentalUri($"/lol/match/v5/matches/{Uri.EscapeDataString(matchId)}/timeline");
        return GetAsync<MatchTimelineDto>(uri, cancellationToken);
    }

    private Uri BuildPlatformUri(string pathAndQuery)
        => new($"https://{_options.PlatformRegion}.api.riotgames.com{pathAndQuery}");

    private Uri BuildContinentalUri(string pathAndQuery)
        => new($"https://{_options.ContinentalRegion}.api.riotgames.com{pathAndQuery}");

    private async Task<RiotApiResult<T>> GetAsync<T>(Uri requestUri, CancellationToken cancellationToken)
    {
        var httpClient = _httpClientFactory.CreateClient(HttpClientName);

        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.TryAddWithoutValidation("X-Riot-Token", _options.ApiKey);

        using var response = await httpClient.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return new RiotApiResult<T>.RateLimited(response.Headers.RetryAfter?.Delta);
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new RiotApiResult<T>.NotFound();
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new RiotApiUnexpectedStatusException(response.StatusCode, requestUri);
        }

        try
        {
            var value = await response.Content.ReadFromJsonAsync<T>(RiotApiJsonOptions.Default, cancellationToken);
            return value is null
                ? new RiotApiResult<T>.ParseError("Response body deserialized to null.")
                : new RiotApiResult<T>.Success(value);
        }
        catch (JsonException ex)
        {
            return new RiotApiResult<T>.ParseError(ex.Message);
        }
    }
}
