using Clarity.Domain.ValueObjects;

namespace Clarity.Domain.Entities;

/// <summary>Per Spec §18.1: the four Champion Advisor recommendation buckets.</summary>
public enum ChampionFitBucket
{
    BestFit,
    Potential,
    Challenge,
    Avoid
}

/// <summary>
/// A generated Champion Advisor recommendation (Spec §18). <see cref="FitScore"/> (style + skill
/// profile match) and <see cref="MetaStrengthScore"/> (patch-level winrate/pick data) are kept as
/// separate, independently labelled axes — a champion can be simultaneously strong this patch and
/// a poor fit, and the two are never collapsed into one number.
/// </summary>
public sealed record ChampionRecommendation
{
    public required Guid Id { get; init; }
    public required Guid PlayerProfileId { get; init; }
    public required Guid ChampionProfileId { get; init; }
    public required ChampionFitBucket Bucket { get; init; }
    public required decimal FitScore { get; init; }
    public required decimal MetaStrengthScore { get; init; }
    public required string Reason { get; init; }
    public required EngineVersion EngineVersion { get; init; }
    public required DateTimeOffset GeneratedAtUtc { get; init; }
}
