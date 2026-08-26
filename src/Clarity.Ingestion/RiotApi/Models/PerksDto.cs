namespace Clarity.Ingestion.RiotApi.Models;

public sealed record PerksDto
{
    public required PerkStatsDto StatPerks { get; init; }

    public required IReadOnlyList<PerkStyleDto> Styles { get; init; }
}

public sealed record PerkStatsDto
{
    public required int Offense { get; init; }

    public required int Flex { get; init; }

    public required int Defense { get; init; }
}

public sealed record PerkStyleDto
{
    public required string Description { get; init; }

    public required int Style { get; init; }

    public required IReadOnlyList<PerkStyleSelectionDto> Selections { get; init; }
}

public sealed record PerkStyleSelectionDto
{
    public required int Perk { get; init; }

    public required int Var1 { get; init; }

    public required int Var2 { get; init; }

    public required int Var3 { get; init; }
}
