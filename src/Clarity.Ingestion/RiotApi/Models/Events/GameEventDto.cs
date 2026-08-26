namespace Clarity.Ingestion.RiotApi.Models.Events;

/// <summary>
/// Base type for a single Timeline-V5 event (Spec §8.1). Deserialization is handled entirely by
/// <see cref="Clarity.Ingestion.RiotApi.Json.GameEventDtoJsonConverter"/>, which switches on the
/// "type" discriminator field and falls back to <see cref="UnknownGameEventDto"/> for any type not
/// explicitly modeled — deserializing an event stream must never throw just because Riot ships a
/// new event type.
/// </summary>
public abstract record GameEventDto
{
    public required long Timestamp { get; init; }

    public required string Type { get; init; }
}
