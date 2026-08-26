using System.Text.Json;
using System.Text.Json.Serialization;
using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.GameState.Json;

/// <summary>
/// Reads the "type" discriminator on a Timeline-V5 event and deserializes into the matching
/// NormalizedGameEvent derived type, or UnknownGameEvent if unrecognized. Symmetric: also used
/// to write events (serializing by runtime type), so this same converter round-trips both raw
/// Riot timeline JSON (Reconstruct's input) and Clarity's own persisted normalized_events_json
/// (Reconstruct's output, stored by AnalysisPipelineOrchestrator) — the normalized shape mirrors
/// Riot's real field names directly, so no separate storage format is needed.
/// </summary>
public sealed class NormalizedGameEventJsonConverter : JsonConverter<NormalizedGameEvent>
{
    public override NormalizedGameEvent Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        var type = root.TryGetProperty("type", out var typeProperty) ? typeProperty.GetString() : null;
        var rawJson = root.GetRawText();

        return type switch
        {
            "CHAMPION_KILL" => Deserialize<ChampionKillEvent>(rawJson, options),
            "WARD_PLACED" => Deserialize<WardPlacedEvent>(rawJson, options),
            "WARD_KILL" => Deserialize<WardKilledEvent>(rawJson, options),
            "BUILDING_KILL" => Deserialize<BuildingDestroyedEvent>(rawJson, options),
            "ELITE_MONSTER_KILL" => Deserialize<MonsterKilledEvent>(rawJson, options),
            "ITEM_PURCHASED" => Deserialize<ItemPurchasedEvent>(rawJson, options),
            "SKILL_LEVEL_UP" => Deserialize<SkillLevelUpEvent>(rawJson, options),
            "LEVEL_UP" => Deserialize<LevelUpEvent>(rawJson, options),
            _ => ReadUnknown(root, type),
        };
    }

    public override void Write(Utf8JsonWriter writer, NormalizedGameEvent value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value, value.GetType(), options);

    private static T Deserialize<T>(string rawJson, JsonSerializerOptions options)
        where T : NormalizedGameEvent
        => JsonSerializer.Deserialize<T>(rawJson, options)
           ?? throw new GameStateReconstructionException($"Timeline event of type {typeof(T).Name} deserialized to null.");

    private static UnknownGameEvent ReadUnknown(JsonElement root, string? type)
    {
        var rawProperties = new Dictionary<string, JsonElement>();
        foreach (var property in root.EnumerateObject())
        {
            rawProperties[property.Name] = property.Value.Clone();
        }

        return new UnknownGameEvent
        {
            Timestamp = root.TryGetProperty("timestamp", out var timestampProperty) ? timestampProperty.GetInt64() : 0,
            Type = type ?? "UNKNOWN",
            RawProperties = rawProperties,
        };
    }
}
