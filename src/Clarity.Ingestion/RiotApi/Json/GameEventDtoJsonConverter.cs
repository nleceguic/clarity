using System.Text.Json;
using System.Text.Json.Serialization;
using Clarity.Ingestion.RiotApi.Models.Events;

namespace Clarity.Ingestion.RiotApi.Json;

/// <summary>
/// Reads the "type" discriminator on a Timeline-V5 event and deserializes into the matching
/// derived DTO, or <see cref="UnknownGameEventDto"/> if the type isn't one Clarity models yet.
/// Registered only for the exact <see cref="GameEventDto"/> type, so deserializing a concrete
/// derived type (e.g. ChampionKillEventDto) inside this converter does not recurse back into it.
/// </summary>
public sealed class GameEventDtoJsonConverter : JsonConverter<GameEventDto>
{
    public override GameEventDto Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        var type = root.TryGetProperty("type", out var typeProperty) ? typeProperty.GetString() : null;
        var rawJson = root.GetRawText();

        return type switch
        {
            "CHAMPION_KILL" => Deserialize<ChampionKillEventDto>(rawJson, options),
            "WARD_PLACED" => Deserialize<WardPlacedEventDto>(rawJson, options),
            "WARD_KILL" => Deserialize<WardKillEventDto>(rawJson, options),
            "ELITE_MONSTER_KILL" => Deserialize<EliteMonsterKillEventDto>(rawJson, options),
            "BUILDING_KILL" => Deserialize<BuildingKillEventDto>(rawJson, options),
            "ITEM_PURCHASED" => Deserialize<ItemPurchasedEventDto>(rawJson, options),
            "SKILL_LEVEL_UP" => Deserialize<SkillLevelUpEventDto>(rawJson, options),
            "LEVEL_UP" => Deserialize<LevelUpEventDto>(rawJson, options),
            _ => ReadUnknown(root, type),
        };
    }

    public override void Write(Utf8JsonWriter writer, GameEventDto value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value, value.GetType(), options);

    private static T Deserialize<T>(string rawJson, JsonSerializerOptions options)
        where T : GameEventDto
        => JsonSerializer.Deserialize<T>(rawJson, options)
           ?? throw new JsonException($"Timeline event of type {typeof(T).Name} deserialized to null.");

    private static UnknownGameEventDto ReadUnknown(JsonElement root, string? type)
    {
        var rawProperties = new Dictionary<string, JsonElement>();
        foreach (var property in root.EnumerateObject())
        {
            rawProperties[property.Name] = property.Value.Clone();
        }

        return new UnknownGameEventDto
        {
            Timestamp = root.TryGetProperty("timestamp", out var timestampProperty) ? timestampProperty.GetInt64() : 0,
            Type = type ?? "UNKNOWN",
            RawProperties = rawProperties,
        };
    }
}
