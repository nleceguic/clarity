namespace Clarity.ChampionAdvisor.Models;

/// <summary>
/// One named dimension's contribution to a <see cref="FitScoreResult"/> — structured data, not
/// prose (Spec §18.2: prose generation from this data is Phase 15's job for the AI Coach).
/// <see cref="PlayerValue"/> and <see cref="ChampionValue"/> are the two raw [0,1] inputs that were
/// compared; <see cref="FitContribution"/> is the resulting per-dimension fit score, also in [0,1],
/// before <see cref="FitScoreEngine"/>'s weighting is applied.
/// </summary>
public sealed record FitDimensionFact
{
    public required string Dimension { get; init; }
    public required decimal PlayerValue { get; init; }
    public required decimal ChampionValue { get; init; }
    public required decimal FitContribution { get; init; }
}

/// <summary>
/// Output of <see cref="Clarity.ChampionAdvisor.FitScoreEngine"/> (Spec §18.2). <see cref="FitScore"/>
/// is the style/skill-profile match only; <see cref="MetaStrengthScore"/> is carried alongside as a
/// completely separate, un-blended axis — see <see cref="Clarity.Domain.Entities.ChampionRecommendation"/>'s
/// doc comment. <see cref="DimensionFacts"/> is the full, ordered breakdown every "why this fits" /
/// "what to improve" explanation is built from.
/// </summary>
public sealed record FitScoreResult
{
    public required decimal FitScore { get; init; }
    public required decimal MetaStrengthScore { get; init; }
    public required IReadOnlyList<FitDimensionFact> DimensionFacts { get; init; }
}
