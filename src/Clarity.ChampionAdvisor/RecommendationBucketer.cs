using Clarity.ChampionAdvisor.Models;
using Clarity.Domain.Entities;

namespace Clarity.ChampionAdvisor;

/// <summary>
/// Classifies a <see cref="FitScoreResult"/> into one of the four Spec §18.2 buckets and produces
/// structured "why"/"what to improve" explanation data. Bucket boundaries and the
/// strength/improvement cutoffs are named constants — deliberately reviewable, not tuned per call.
/// </summary>
public static class RecommendationBucketer
{
    public const decimal BestFitThreshold = 0.75m;
    public const decimal PotentialThreshold = 0.55m;
    public const decimal ChallengeThreshold = 0.35m;
    // below ChallengeThreshold => Avoid

    /// <summary>A dimension at or above this <see cref="FitDimensionFact.FitContribution"/> is reported as a strength.</summary>
    public const decimal StrengthContributionThreshold = 0.70m;

    /// <summary>A dimension below this <see cref="FitDimensionFact.FitContribution"/> is reported as something to improve.</summary>
    public const decimal ImprovementContributionThreshold = 0.50m;

    public static ChampionFitBucket Bucket(FitScoreResult fitScoreResult) => fitScoreResult.FitScore switch
    {
        _ when fitScoreResult.FitScore >= BestFitThreshold => ChampionFitBucket.BestFit,
        _ when fitScoreResult.FitScore >= PotentialThreshold => ChampionFitBucket.Potential,
        _ when fitScoreResult.FitScore >= ChallengeThreshold => ChampionFitBucket.Challenge,
        _ => ChampionFitBucket.Avoid,
    };

    public static ChampionRecommendationResult Classify(FitScoreResult fitScoreResult, string championName)
    {
        var bucket = Bucket(fitScoreResult);

        var strengths = fitScoreResult.DimensionFacts
            .Where(f => f.FitContribution >= StrengthContributionThreshold)
            .OrderByDescending(f => f.FitContribution)
            .ToList();

        var improvements = fitScoreResult.DimensionFacts
            .Where(f => f.FitContribution < ImprovementContributionThreshold)
            .OrderBy(f => f.FitContribution)
            .ToList();

        var reason = BuildReason(bucket, fitScoreResult, championName, strengths, improvements);

        return new ChampionRecommendationResult
        {
            Bucket = bucket,
            FitScore = fitScoreResult.FitScore,
            MetaStrengthScore = fitScoreResult.MetaStrengthScore,
            Strengths = strengths,
            Improvements = improvements,
            Reason = reason,
        };
    }

    /// <summary>
    /// A minimal, fully deterministic label — not natural-language coaching prose. Just enough for
    /// the persisted entity's required <c>Reason</c> column to be non-empty and traceable back to the
    /// structured facts; Phase 15's AI Coach is what turns <see cref="FitDimensionFact"/> data into
    /// actual sentences.
    /// </summary>
    private static string BuildReason(
        ChampionFitBucket bucket,
        FitScoreResult fitScoreResult,
        string championName,
        IReadOnlyList<FitDimensionFact> strengths,
        IReadOnlyList<FitDimensionFact> improvements)
    {
        var topStrength = strengths.Count > 0 ? strengths[0].Dimension : "none";
        var topImprovement = improvements.Count > 0 ? improvements[0].Dimension : "none";
        return $"{championName}: {bucket} (fit={fitScoreResult.FitScore:0.00}, meta={fitScoreResult.MetaStrengthScore:0.00}); top strength={topStrength}; top improvement={topImprovement}";
    }
}
