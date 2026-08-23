using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Domain.Entities;

/// <summary>
/// One row of the Player Knowledge Engine's output (Spec §12/§13): what a
/// <see cref="Participant"/> could reasonably have known about one <see cref="Subject"/>
/// (e.g. "ENEMY_JUNGLER", "ENEMY_FLASH_TOP") at one timestamp. Immutable — each engine run
/// produces new, separately stored rows rather than overwriting history (Spec §11 closing note).
/// </summary>
public sealed record PlayerKnowledgeState
{
    public required Guid Id { get; init; }
    public required Guid ParticipantId { get; init; }
    public required int TimestampMs { get; init; }
    public required string Subject { get; init; }
    public required KnowledgeState State { get; init; }
    public string? ValueJson { get; init; }
    public required Confidence Confidence { get; init; }
    public required InformationSource Source { get; init; }
    public required EngineVersion EngineVersion { get; init; }
}
