namespace Clarity.Domain.Entities;

/// <summary>
/// An ingested match. Immutable once stored — raw ingested facts are never mutated
/// (Spec §10.3). 1—N <see cref="Participant"/> (10); 1—1 <see cref="Timeline"/>.
/// </summary>
public sealed record Match
{
    public required Guid Id { get; init; }
    public required string RiotMatchId { get; init; }
    public required string GameVersion { get; init; }
    public required int QueueId { get; init; }
    public required DateTimeOffset GameStartUtc { get; init; }
    public required int DurationSeconds { get; init; }
}
