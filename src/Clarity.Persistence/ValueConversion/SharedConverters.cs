using System.Text.Json;
using Clarity.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Clarity.Persistence.ValueConversion;

/// <summary>
/// Reusable EF Core value converters for the Domain value objects, shared across every
/// <c>IEntityTypeConfiguration&lt;T&gt;</c> that maps a <see cref="Confidence"/> or
/// <see cref="EngineVersion"/> column, and for the small number of structured-but-JSONB
/// columns called out in Phase 2 (evidence_json, shared decision-point id lists).
/// </summary>
public static class SharedConverters
{
    public static readonly ValueConverter<Confidence, decimal> Confidence =
        new(v => v.Value, v => new Confidence(v));

    public static readonly ValueConverter<EngineVersion, string> EngineVersion =
        new(
            v => v.ToString(),
            v => ParseEngineVersion(v));

    public static readonly ValueConverter<IReadOnlyList<Guid>, string> GuidListToJson =
        new(
            v => JsonSerializer.Serialize(v, JsonOptions),
            v => JsonSerializer.Deserialize<List<Guid>>(v, JsonOptions) ?? new List<Guid>());

    public static readonly ValueConverter<List<Guid>, string> MutableGuidListToJson =
        new(
            v => JsonSerializer.Serialize(v, JsonOptions),
            v => JsonSerializer.Deserialize<List<Guid>>(v, JsonOptions) ?? new List<Guid>());

    private static readonly JsonSerializerOptions JsonOptions = new();

    private static Clarity.Domain.ValueObjects.EngineVersion ParseEngineVersion(string value)
    {
        var parts = value.Split('.');
        return new Clarity.Domain.ValueObjects.EngineVersion(
            int.Parse(parts[0]),
            int.Parse(parts[1]),
            int.Parse(parts[2]));
    }
}
