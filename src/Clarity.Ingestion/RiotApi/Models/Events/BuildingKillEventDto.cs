using Clarity.Ingestion.RiotApi.Models;

namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record BuildingKillEventDto : GameEventDto
{
    public required int TeamId { get; init; }

    public required string BuildingType { get; init; }

    public required string LaneType { get; init; }

    public string? TowerType { get; init; }

    public required int KillerId { get; init; }

    /// <summary>Riot omits this field entirely (not an empty array) when a kill has no assists.</summary>
    public IReadOnlyList<int> AssistingParticipantIds { get; init; } = [];

    /// <summary>Nested "position": {x, y} per Riot's API reference — not flat x/y fields on the event.</summary>
    public required PositionDto Position { get; init; }
}
