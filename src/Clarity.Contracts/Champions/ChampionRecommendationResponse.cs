namespace Clarity.Contracts.Champions;

/// <summary>
/// GET /api/v1/champions/recommendations (Spec §18.2). <see cref="FitScore"/> and
/// <see cref="MetaStrengthScore"/> are kept as two completely separate axes (Phase 13's explicit
/// requirement) and each pairs with its own Confidence field per the "never a bare probability" rule.
/// Both are deterministic, formula-computed values (Fit Score: Phase 13's documented weighted
/// formula; Meta Strength: a manually-curated static reference value) rather than statistically
/// modeled probabilities, so both confidences are fixed at 1.0 — "this is exactly the value the
/// formula/reviewer produced," not "this is empirically certain."
/// </summary>
public sealed record ChampionRecommendationResponse(
    int ChampionId,
    string ChampionName,
    string Bucket,
    decimal FitScore,
    decimal FitScoreConfidence,
    decimal MetaStrengthScore,
    decimal MetaStrengthScoreConfidence,
    string Reason,
    DateTimeOffset GeneratedAtUtc);
