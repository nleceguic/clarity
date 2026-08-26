namespace Clarity.Ingestion.RiotApi.Models;

public sealed record TeamDto
{
    public required int TeamId { get; init; }

    public required bool Win { get; init; }

    public required IReadOnlyList<BanDto> Bans { get; init; }

    public required ObjectivesDto Objectives { get; init; }
}

public sealed record BanDto
{
    public required int ChampionId { get; init; }

    public required int PickTurn { get; init; }
}

public sealed record ObjectivesDto
{
    public required ObjectiveDto Baron { get; init; }

    public required ObjectiveDto Champion { get; init; }

    public required ObjectiveDto Dragon { get; init; }

    /// <summary>Void Grubs, added as an objective category in the 2024 season (Riot field name "horde"). Not marked required by Riot's own API reference — absent from matches played before that patch. Kept nullable.</summary>
    public ObjectiveDto? Horde { get; init; }

    public required ObjectiveDto Inhibitor { get; init; }

    public required ObjectiveDto RiftHerald { get; init; }

    public required ObjectiveDto Tower { get; init; }

    /// <summary>Atakhan, the mid-game objective added in the 2025 season. Not required — absent from matches played before that patch. Kept nullable.</summary>
    public ObjectiveDto? Atakhan { get; init; }
}

public sealed record ObjectiveDto
{
    public required bool First { get; init; }

    public required int Kills { get; init; }
}
