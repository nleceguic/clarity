using Clarity.Ingestion.RiotApi.Models;

namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record EliteMonsterKillEventDto : GameEventDto
{
    public required int KillerId { get; init; }

    public required int KillerTeamId { get; init; }

    public required string MonsterType { get; init; }

    public string? MonsterSubType { get; init; }

    public int Bounty { get; init; }

    public required IReadOnlyList<int> AssistingParticipantIds { get; init; }

    /// <summary>Nested "position": {x, y} per Riot's API reference — not flat x/y fields on the event.</summary>
    public required PositionDto Position { get; init; }
}
