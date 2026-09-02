using Clarity.Domain.Enums;

namespace Clarity.Domain.Entities;

/// <summary>
/// One of the ten players in a <see cref="Match"/>. 1—N <see cref="DecisionPoint"/>.
/// </summary>
public sealed record Participant
{
    public required Guid Id { get; init; }
    public required Guid MatchId { get; init; }
    public required Guid AccountId { get; init; }
    public required string Puuid { get; init; }
    public required int ChampionId { get; init; }
    public required string ChampionName { get; init; }
    public required int TeamId { get; init; }
    public required Role Role { get; init; }
    public required bool Win { get; init; }
}
