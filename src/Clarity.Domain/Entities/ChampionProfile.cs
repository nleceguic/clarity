namespace Clarity.Domain.Entities;

/// <summary>
/// Versioned champion characteristic reference data (Spec §18.1c) — seeded from public community
/// consensus + patch data, reviewed manually. Mutable: refreshed on a documented per-patch cadence.
/// </summary>
public sealed class ChampionProfile
{
    public required Guid Id { get; init; }
    public required int ChampionId { get; init; }
    public required string ChampionName { get; set; }
    public required string PatchVersion { get; set; }
    public required decimal MechanicalDifficulty { get; set; }
    public required decimal MacroComplexity { get; set; }
    public required decimal SkillshotDependency { get; set; }

    /// <summary>Added Phase 13 (Spec §18.1c) — combo/ability-sequencing complexity, distinct from raw skillshot-aim dependency.</summary>
    public required decimal ComboComplexity { get; set; }
    public required decimal TeamDependency { get; set; }
    public required decimal ScalingCurve { get; set; }
    public required decimal SnowballPotential { get; set; }

    /// <summary>
    /// Added Phase 13 (Spec §18.1c) — patch-level pick/winrate strength, kept fully separate from
    /// <see cref="ChampionRecommendation.FitScore"/>: a champion can be simultaneously strong this
    /// patch and a poor personal fit. Static for MVP (manually curated alongside the other
    /// characteristics, see <c>Clarity.ChampionAdvisor.ChampionReferenceData</c>) — a patch-sensitive
    /// production deployment would need a real live data source (e.g. a stats-site scrape or the
    /// LoL esports/challenger API) instead of a hand-maintained constant.
    /// </summary>
    public required decimal MetaStrength { get; set; }
    public required DateTimeOffset LastReviewedAtUtc { get; set; }
}
