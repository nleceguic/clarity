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

    public static ChampionRecommendationResult Classify(FitScoreResult fitScoreResult, string championName, string locale = "en")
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

        var reason = BuildReason(bucket, fitScoreResult, championName, strengths, improvements, locale);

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

    /// <summary>Fixed, reviewable phrasing per dimension — still fully deterministic template
    /// substitution, not generated prose (Phase 15's AI Coach is the only place that generates actual
    /// sentences from structured data; this stays a lookup table, per Spec §18.2). One table per
    /// supported locale.</summary>
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, (string Strength, string Improvement)>> DimensionPhrases =
        new Dictionary<string, IReadOnlyDictionary<string, (string, string)>>
        {
            ["en"] = new Dictionary<string, (string, string)>
            {
                ["Aggression"] = ("your aggression and risk-taking line up with how much this champion rewards snowballing",
                    "this champion rewards more aggressive, risk-taking play than your recent games show"),
                ["Scaling"] = ("your farm/scaling tendency matches this champion's power curve",
                    "this champion's power curve doesn't match how you tend to pace a game"),
                ["Mechanical"] = ("your execution supports this champion's mechanical demands",
                    "this champion demands more mechanical precision than your recent games show"),
                ["Macro"] = ("your decision-making supports this champion's macro demands",
                    "this champion rewards stronger macro decision-making than you've shown recently"),
                ["SkillshotCombo"] = ("your execution suits this champion's skillshot/combo reliance",
                    "this champion leans on skillshots and combos more than your recent games show"),
                ["TeamDependency"] = ("you show up for skirmishes and teamfights, which this champion needs",
                    "this champion needs more teamfight participation than you currently show"),
            },
            ["es"] = new Dictionary<string, (string, string)>
            {
                ["Aggression"] = ("tu agresividad y toma de riesgos encajan con cuánto premia este campeón el snowball",
                    "este campeón premia un juego más agresivo y arriesgado del que muestras en tus partidas recientes"),
                ["Scaling"] = ("tu tendencia a farmear/escalar coincide con la curva de poder de este campeón",
                    "la curva de poder de este campeón no coincide con el ritmo que sueles llevar en partida"),
                ["Mechanical"] = ("tu ejecución respalda las exigencias mecánicas de este campeón",
                    "este campeón exige más precisión mecánica de la que muestras en tus partidas recientes"),
                ["Macro"] = ("tu toma de decisiones respalda las exigencias de macro de este campeón",
                    "este campeón premia una toma de decisiones de macro más sólida de la que has mostrado últimamente"),
                ["SkillshotCombo"] = ("tu ejecución encaja con la dependencia de skillshots/combos de este campeón",
                    "este campeón depende de skillshots y combos más de lo que muestran tus partidas recientes"),
                ["TeamDependency"] = ("te involucras en escaramuzas y peleas en grupo, que es lo que este campeón necesita",
                    "este campeón necesita más participación en peleas en grupo de la que muestras actualmente"),
            },
        };

    /// <summary>
    /// Full-sentence prose, but still template substitution over <see cref="FitDimensionFact"/> data —
    /// every clause traces back to a named, independently-computed dimension, nothing is generated.
    /// Phase 15's AI Coach remains the only place that writes genuinely generated sentences; this is a
    /// richer lookup-table template, not that.
    /// </summary>
    private static string BuildReason(
        ChampionFitBucket bucket,
        FitScoreResult fitScoreResult,
        string championName,
        IReadOnlyList<FitDimensionFact> strengths,
        IReadOnlyList<FitDimensionFact> improvements,
        string locale)
    {
        if (locale == "es")
        {
            var bucketLabelEs = bucket switch
            {
                ChampionFitBucket.BestFit => "la mejor opción",
                ChampionFitBucket.Potential => "una opción con potencial",
                ChampionFitBucket.Challenge => "una opción de reto",
                ChampionFitBucket.Avoid => "no una buena opción ahora mismo",
                _ => bucket.ToString(),
            };

            var strengthClausesEs = strengths.Take(2).Select(f => Phrase(f.Dimension, locale).Strength).ToList();
            var improvementClausesEs = improvements.Take(2).Select(f => Phrase(f.Dimension, locale).Improvement).ToList();

            var sentenceEs = $"{championName} parece {bucketLabelEs} para ti ({fitScoreResult.FitScore:P0} de encaje).";
            sentenceEs += strengthClausesEs.Count > 0
                ? $" A su favor: {string.Join("; ", strengthClausesEs)}."
                : " Ninguna dimensión destaca especialmente como fortaleza.";
            sentenceEs += improvementClausesEs.Count > 0
                ? $" Ten en cuenta: {string.Join("; ", improvementClausesEs)}."
                : "";

            return sentenceEs;
        }

        var bucketLabel = bucket switch
        {
            ChampionFitBucket.BestFit => "a best fit",
            ChampionFitBucket.Potential => "a solid potential pick",
            ChampionFitBucket.Challenge => "a challenge pick",
            ChampionFitBucket.Avoid => "not a good fit right now",
            _ => bucket.ToString(),
        };

        var strengthClauses = strengths.Take(2).Select(f => Phrase(f.Dimension, locale).Strength).ToList();
        var improvementClauses = improvements.Take(2).Select(f => Phrase(f.Dimension, locale).Improvement).ToList();

        var sentence = $"{championName} looks like {bucketLabel} for you ({fitScoreResult.FitScore:P0} match).";
        sentence += strengthClauses.Count > 0
            ? $" In its favor: {string.Join("; ", strengthClauses)}."
            : " No dimension stands out as a particular strength.";
        sentence += improvementClauses.Count > 0
            ? $" Worth knowing: {string.Join("; ", improvementClauses)}."
            : "";

        return sentence;
    }

    private static (string Strength, string Improvement) Phrase(string dimension, string locale)
    {
        var table = DimensionPhrases.TryGetValue(locale, out var localeTable) ? localeTable : DimensionPhrases["en"];
        return table.TryGetValue(dimension, out var phrase) ? phrase : (dimension, dimension);
    }
}
