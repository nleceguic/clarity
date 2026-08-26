using System.Text.Json;

namespace Clarity.Analysis.GameState.Models.Events;

/// <summary>Fallback for any Timeline-V5 event type not in the 8 modeled types — e.g. OBJECTIVE_BOUNTY_PRESTART, seen in the Phase 4 fixture. Never guessed into a wrong bucket.</summary>
public sealed record UnknownGameEvent : NormalizedGameEvent
{
    public required IReadOnlyDictionary<string, JsonElement> RawProperties { get; init; }
}
