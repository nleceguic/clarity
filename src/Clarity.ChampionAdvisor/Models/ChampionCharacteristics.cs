namespace Clarity.ChampionAdvisor.Models;

/// <summary>
/// One champion's versioned characteristic reference data (Spec §18.1c) — the in-memory shape
/// <see cref="Clarity.ChampionAdvisor.ChampionReferenceData"/> seeds and
/// <see cref="Clarity.ChampionAdvisor.FitScoreEngine"/> consumes. Every dimension below except
/// <see cref="MetaStrength"/> is a decimal in [0,1]; mirrors
/// <c>Clarity.Domain.Entities.ChampionProfile</c> field-for-field so mapping one into the other for
/// persistence is pure data copying, never a redesign.
/// </summary>
public sealed record ChampionCharacteristics
{
    public required int ChampionId { get; init; }
    public required string ChampionName { get; init; }
    public required string PatchVersion { get; init; }

    /// <summary>How much of the champion's power comes from mechanical execution — combo/kite/animation-cancel precision — rather than decision-making.</summary>
    public required decimal MechanicalDifficulty { get; init; }

    /// <summary>How much the champion demands map-wide macro decision-making (pathing, objective timing, wave management) to function well.</summary>
    public required decimal MacroComplexity { get; init; }

    /// <summary>How much of the champion's kit is skillshots (aim-dependent, dodgeable) rather than guaranteed-hit/targeted effects.</summary>
    public required decimal SkillshotDependency { get; init; }

    /// <summary>How intricate the champion's ability sequencing/combo order is, independent of raw aim (Spec §18.1c: kept distinct from <see cref="SkillshotDependency"/>).</summary>
    public required decimal ComboComplexity { get; init; }

    /// <summary>How much the champion's win condition depends on teammates (peel, follow-up CC, engage threat) rather than functioning alone.</summary>
    public required decimal TeamDependency { get; init; }

    /// <summary>Where the champion's power curve peaks — low = strong early/falls off, high = weak early/dominant late.</summary>
    public required decimal ScalingCurve { get; init; }

    /// <summary>How much a small early lead compounds into a much larger one for this champion (snowball-y champions reward and demand aggression).</summary>
    public required decimal SnowballPotential { get; init; }

    /// <summary>
    /// Current-patch pick/winrate strength — see the field-level doc comment on
    /// <c>Clarity.Domain.Entities.ChampionProfile.MetaStrength</c> for why this is a static MVP value.
    /// Deliberately excluded from <see cref="Clarity.ChampionAdvisor.FitScoreEngine"/>'s formula.
    /// </summary>
    public required decimal MetaStrength { get; init; }
}
