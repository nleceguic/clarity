using Clarity.Ingestion.RiotApi.Models;

namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record ChampionKillEventDto : GameEventDto
{
    public required int KillerId { get; init; }

    public required int VictimId { get; init; }

    /// <summary>Riot omits this field entirely (not an empty array) when a kill has no assists.</summary>
    public IReadOnlyList<int> AssistingParticipantIds { get; init; } = [];

    /// <summary>Nested "position": {x, y} per Riot's API reference — not flat x/y fields on the event.</summary>
    public required PositionDto Position { get; init; }

    public required int Bounty { get; init; }

    public required int KillStreakLength { get; init; }

    public int ShutdownBounty { get; init; }
}
