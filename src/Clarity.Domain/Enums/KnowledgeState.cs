namespace Clarity.Domain.Enums;

/// <summary>
/// Per Spec §13.1: what a participant could reasonably have known at a timestamp,
/// as distinct from the real game state at that same timestamp.
/// </summary>
public enum KnowledgeState
{
    Observed,
    LastKnown,
    Inferred,
    Unknown
}
