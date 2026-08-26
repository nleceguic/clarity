using System.Text.Json;

namespace Clarity.Ingestion.RiotApi.Models.Events;

/// <summary>
/// Fallback for any Timeline-V5 event type not explicitly modeled. Holds every raw field Riot
/// sent so callers can still inspect an unrecognized event without the converter throwing.
/// </summary>
public sealed record UnknownGameEventDto : GameEventDto
{
    public required IReadOnlyDictionary<string, JsonElement> RawProperties { get; init; }
}
