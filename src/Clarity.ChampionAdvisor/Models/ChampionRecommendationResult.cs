using Clarity.Domain.Entities;

namespace Clarity.ChampionAdvisor.Models;

/// <summary>
/// Output of <see cref="Clarity.ChampionAdvisor.RecommendationBucketer"/> (Spec §18.2) — a bucketed
/// recommendation plus structured "why this fits" / "what to improve" facts. <see cref="Strengths"/>
/// and <see cref="Improvements"/> are the same <see cref="FitDimensionFact"/> data
/// <see cref="Clarity.ChampionAdvisor.FitScoreEngine"/> already produced, just split by whether that
/// dimension helped or hurt the score — never prose (prose generation from this structured data is
/// Phase 15's job for the AI Coach). <see cref="Reason"/> is a minimal deterministic label for the
/// persisted entity's required, existing <c>Reason</c> string column — not narrative coaching text.
/// </summary>
public sealed record ChampionRecommendationResult
{
    public required ChampionFitBucket Bucket { get; init; }
    public required decimal FitScore { get; init; }
    public required decimal MetaStrengthScore { get; init; }
    public required IReadOnlyList<FitDimensionFact> Strengths { get; init; }
    public required IReadOnlyList<FitDimensionFact> Improvements { get; init; }
    public required string Reason { get; init; }
}
