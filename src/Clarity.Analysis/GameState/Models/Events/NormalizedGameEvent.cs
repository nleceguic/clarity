namespace Clarity.Analysis.GameState.Models.Events;

/// <summary>
/// Base type for one Timeline-V5 event, normalized into Clarity.Analysis's own strongly-typed
/// shape. Deserialization is handled by NormalizedGameEventJsonConverter, which switches on the
/// "type" discriminator and falls back to UnknownGameEvent for anything not modeled below — an
/// unrecognized event must never throw or be silently dropped.
/// </summary>
public abstract record NormalizedGameEvent
{
    public required long Timestamp { get; init; }
    public required string Type { get; init; }
}
