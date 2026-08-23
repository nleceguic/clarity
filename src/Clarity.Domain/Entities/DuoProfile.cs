namespace Clarity.Domain.Entities;

/// <summary>
/// A linked pair of players (e.g. jungler+top) analyzed for coordination (Spec §11, V1 scope
/// per §28B). Mutable: accumulates shared decision points as more co-played matches are analyzed.
/// </summary>
public sealed class DuoProfile
{
    public required Guid Id { get; init; }
    public required Guid PlayerAId { get; init; }
    public required Guid PlayerBId { get; init; }
    public List<Guid> SharedDecisionPointIds { get; init; } = [];
    public required DateTimeOffset CreatedAtUtc { get; init; }
}
