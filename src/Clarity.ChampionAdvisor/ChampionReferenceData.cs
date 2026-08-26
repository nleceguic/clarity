using Clarity.ChampionAdvisor.Models;
using Clarity.Domain.Entities;

namespace Clarity.ChampionAdvisor;

/// <summary>
/// Versioned, manually-curated champion characteristic reference data (Spec §18.1c).
///
/// MVP SCOPE REDUCTION (deliberate, per this phase's instructions): seeds only a curated subset of
/// jungle champions rather than the full champion roster, so every value below can be sanity-checked
/// by a human reviewer against public knowledge of the champion instead of trusting an unauditable
/// bulk import. <see cref="ChampionCharacteristics"/> is a flat, uniform record — adding champion
/// #19 onward is purely appending another entry to <see cref="Champions"/>, never a schema or
/// engine change.
///
/// Every numeric dimension is this reviewer's own decimal-in-[0,1] judgment call for the
/// <see cref="CurrentPatchVersion"/> snapshot below, not sourced from a live stats feed — see
/// <see cref="ChampionCharacteristics.MetaStrength"/>'s doc comment for why that specific field
/// would need a real data source before any patch-sensitive production use.
/// </summary>
public static class ChampionReferenceData
{
    public const string CurrentPatchVersion = "14.1";

    public static readonly IReadOnlyList<ChampionCharacteristics> Champions =
    [
        // Low-mechanical, team-dependent engage tank — bandage-grab is a skillshot but the rest of the kit is point-and-click.
        new() { ChampionId = 32, ChampionName = "Amumu", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.20m, MacroComplexity = 0.30m, SkillshotDependency = 0.25m, ComboComplexity = 0.15m, TeamDependency = 0.80m, ScalingCurve = 0.40m, SnowballPotential = 0.65m, MetaStrength = 0.55m },

        // High-mechanical, high-skillshot, self-sufficient early-game snowball champion — the archetypal "hard jungler."
        new() { ChampionId = 64, ChampionName = "Lee Sin", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.90m, MacroComplexity = 0.75m, SkillshotDependency = 0.85m, ComboComplexity = 0.80m, TeamDependency = 0.25m, ScalingCurve = 0.20m, SnowballPotential = 0.90m, MetaStrength = 0.60m },

        // Low-everything duelist hypercarry — true-damage ult and resets do the work; scales hardest of any champion on this list.
        new() { ChampionId = 11, ChampionName = "Master Yi", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.25m, MacroComplexity = 0.20m, SkillshotDependency = 0.10m, ComboComplexity = 0.15m, TeamDependency = 0.15m, ScalingCurve = 0.90m, SnowballPotential = 0.55m, MetaStrength = 0.50m },

        // Point-and-click sustain jungler, low mechanical ceiling, moderate all-around snowball via ult pick threat.
        new() { ChampionId = 19, ChampionName = "Warwick", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.20m, MacroComplexity = 0.25m, SkillshotDependency = 0.15m, ComboComplexity = 0.15m, TeamDependency = 0.30m, ScalingCurve = 0.55m, SnowballPotential = 0.50m, MetaStrength = 0.45m },

        // Moderate mechanical bruiser/enforcer — Q skillshot into knockup combo, strong pick potential off her ult.
        new() { ChampionId = 254, ChampionName = "Vi", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.45m, MacroComplexity = 0.45m, SkillshotDependency = 0.40m, ComboComplexity = 0.45m, TeamDependency = 0.45m, ScalingCurve = 0.45m, SnowballPotential = 0.75m, MetaStrength = 0.55m },

        // Form-swapping assassin, high combo complexity for correct spider/human timing, dominant early, falls off hard.
        new() { ChampionId = 60, ChampionName = "Elise", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.80m, MacroComplexity = 0.70m, SkillshotDependency = 0.55m, ComboComplexity = 0.85m, TeamDependency = 0.20m, ScalingCurve = 0.20m, SnowballPotential = 0.80m, MetaStrength = 0.50m },

        // The high-mechanical-ceiling spear-throwing skirmisher — nearly everything is a dodgeable skillshot, brutal early, weak late.
        new() { ChampionId = 76, ChampionName = "Nidalee", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.95m, MacroComplexity = 0.65m, SkillshotDependency = 0.90m, ComboComplexity = 0.75m, TeamDependency = 0.20m, ScalingCurve = 0.15m, SnowballPotential = 0.90m, MetaStrength = 0.45m },

        // Marksman-jungle hypercarry with a genuine skill ceiling (mark management, hop-based mobility) and a very high late-game scaling curve.
        new() { ChampionId = 203, ChampionName = "Kindred", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.55m, MacroComplexity = 0.50m, SkillshotDependency = 0.70m, ComboComplexity = 0.45m, TeamDependency = 0.25m, ScalingCurve = 0.85m, SnowballPotential = 0.45m, MetaStrength = 0.50m },

        // Frost-based engage tank, most of her threat is her AoE ultimate — high team dependency, values setting up teammates over solo carrying.
        new() { ChampionId = 113, ChampionName = "Sejuani", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.35m, MacroComplexity = 0.45m, SkillshotDependency = 0.45m, ComboComplexity = 0.30m, TeamDependency = 0.75m, ScalingCurve = 0.50m, SnowballPotential = 0.75m, MetaStrength = 0.55m },

        // Elastic bruiser-tank, moderate across the board, rewards proactive early pathing without demanding a high mechanical ceiling.
        new() { ChampionId = 154, ChampionName = "Zac", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.40m, MacroComplexity = 0.45m, SkillshotDependency = 0.45m, ComboComplexity = 0.35m, TeamDependency = 0.50m, ScalingCurve = 0.55m, SnowballPotential = 0.55m, MetaStrength = 0.45m },

        // Tunneling burst-diver, mostly targeted abilities, rewards map-macro tunnel usage more than mechanical combos, strong early pressure.
        new() { ChampionId = 421, ChampionName = "Rek'Sai", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.50m, MacroComplexity = 0.55m, SkillshotDependency = 0.25m, ComboComplexity = 0.40m, TeamDependency = 0.20m, ScalingCurve = 0.35m, SnowballPotential = 0.70m, MetaStrength = 0.45m },

        // Skillshot-and-zoning marksman jungler, moderate-high mechanical ceiling (Q reload management, smoke screen positioning).
        new() { ChampionId = 104, ChampionName = "Graves", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.60m, MacroComplexity = 0.50m, SkillshotDependency = 0.55m, ComboComplexity = 0.45m, TeamDependency = 0.20m, ScalingCurve = 0.55m, SnowballPotential = 0.60m, MetaStrength = 0.55m },

        // Dual-form assassin/juggernaut with the highest combo complexity on this list (form choice + full ability sequencing), strong at every stage once online.
        new() { ChampionId = 141, ChampionName = "Kayn", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.80m, MacroComplexity = 0.60m, SkillshotDependency = 0.55m, ComboComplexity = 0.90m, TeamDependency = 0.20m, ScalingCurve = 0.70m, SnowballPotential = 0.75m, MetaStrength = 0.50m },

        // Low-mechanical horse-charge engage — ultimate is a huge team-wide knockback, so most of the value is enabling teammates.
        new() { ChampionId = 120, ChampionName = "Hecarim", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.30m, MacroComplexity = 0.35m, SkillshotDependency = 0.20m, ComboComplexity = 0.20m, TeamDependency = 0.55m, ScalingCurve = 0.55m, SnowballPotential = 0.70m, MetaStrength = 0.50m },

        // High-mechanical time-bending assassin — dense combo sequencing and skillshot placement (W zone, ult return point) for a big burst payoff.
        new() { ChampionId = 245, ChampionName = "Ekko", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.85m, MacroComplexity = 0.65m, SkillshotDependency = 0.75m, ComboComplexity = 0.80m, TeamDependency = 0.25m, ScalingCurve = 0.50m, SnowballPotential = 0.75m, MetaStrength = 0.50m },

        // Flag-and-drag engage enabler — moderate mechanical demand for flag-cannon combos, but the whole kit exists to set up teammates.
        new() { ChampionId = 59, ChampionName = "Jarvan IV", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.50m, MacroComplexity = 0.50m, SkillshotDependency = 0.35m, ComboComplexity = 0.50m, TeamDependency = 0.65m, ScalingCurve = 0.45m, SnowballPotential = 0.70m, MetaStrength = 0.50m },

        // Point-and-click thunder god, lowest mechanical/combo footprint on this list, still punishes a lead hard via the passive.
        new() { ChampionId = 106, ChampionName = "Volibear", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.20m, MacroComplexity = 0.30m, SkillshotDependency = 0.15m, ComboComplexity = 0.15m, TeamDependency = 0.45m, ScalingCurve = 0.45m, SnowballPotential = 0.60m, MetaStrength = 0.45m },

        // Fear-based invade/pick specialist — the whole champion is a macro-timing exercise (fear-farming, crow-storm setups) more than a mechanical one.
        new() { ChampionId = 9, ChampionName = "Fiddlesticks", PatchVersion = CurrentPatchVersion, MechanicalDifficulty = 0.45m, MacroComplexity = 0.80m, SkillshotDependency = 0.50m, ComboComplexity = 0.30m, TeamDependency = 0.55m, ScalingCurve = 0.45m, SnowballPotential = 0.75m, MetaStrength = 0.50m },
    ];

    /// <summary>Maps one curated <see cref="ChampionCharacteristics"/> entry onto the persisted <see cref="ChampionProfile"/> shape, ready for <c>IChampionProfileRepository.UpsertAsync</c>. Pure data copying (Spec §18.1c) — no engine logic lives here.</summary>
    public static ChampionProfile ToChampionProfileEntity(ChampionCharacteristics characteristics, DateTimeOffset reviewedAtUtc) => new()
    {
        Id = Guid.NewGuid(),
        ChampionId = characteristics.ChampionId,
        ChampionName = characteristics.ChampionName,
        PatchVersion = characteristics.PatchVersion,
        MechanicalDifficulty = characteristics.MechanicalDifficulty,
        MacroComplexity = characteristics.MacroComplexity,
        SkillshotDependency = characteristics.SkillshotDependency,
        ComboComplexity = characteristics.ComboComplexity,
        TeamDependency = characteristics.TeamDependency,
        ScalingCurve = characteristics.ScalingCurve,
        SnowballPotential = characteristics.SnowballPotential,
        MetaStrength = characteristics.MetaStrength,
        LastReviewedAtUtc = reviewedAtUtc,
    };
}
