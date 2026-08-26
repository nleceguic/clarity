using System.Text.Json;
using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.GameState.Json;

public static class GameStateJsonOptions
{
    public static readonly JsonSerializerOptions Default = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };
        options.Converters.Add(new NormalizedGameEventJsonConverter());
        return options;
    }
}
