using System.Text.Json;

namespace Clarity.Ingestion.RiotApi.Json;

/// <summary>Shared serializer configuration for all Riot API responses — reused by the real client and by tests deserializing fixtures directly.</summary>
public static class RiotApiJsonOptions
{
    public static readonly JsonSerializerOptions Default = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };
        options.Converters.Add(new GameEventDtoJsonConverter());
        return options;
    }
}
