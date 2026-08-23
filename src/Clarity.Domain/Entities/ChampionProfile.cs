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
    public required decimal TeamDependency { get; set; }
    public required decimal ScalingCurve { get; set; }
    public required decimal SnowballPotential { get; set; }
    public required DateTimeOffset LastReviewedAtUtc { get; set; }
}
