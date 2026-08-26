using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Spec §14.3: quality is derived deterministically from the observable-score, never the outcome —
/// "a gank with a high observable-probability of success that still fails (enemy flashed a summoner
/// the player had no way of knowing was up) is scored Good decision, bad outcome, never Bad." This is
/// "the single most safety-critical piece of logic in the product" (Spec §14.3) and is covered by
/// <c>FalsePositiveRegressionTests</c>.
///
/// The primary safeguard is architectural: <see cref="Classify"/> has no outcome/result parameter at
/// all, and neither does <see cref="Clarity.Domain.Entities.DecisionPoint"/> — there is no code path
/// by which "the player died" could ever reach this method.
///
/// <see cref="ApplyHighObservableSuccessGuard"/> below is a second, explicit, redundant safeguard
/// implementing the spec's example directly as a checkable invariant: a high observable score must
/// never resolve to Bad or Critical. With the threshold constants below it that band is currently
/// unreachable through <see cref="Classify"/>'s own score-band logic — that is by design, not dead
/// code: it is a regression guard against a future maintainer retuning <see cref="BadThreshold"/> or
/// <see cref="QuestionableThreshold"/> without re-checking this invariant, exactly the kind of silent
/// classification-threshold drift Spec §32.3 calls out as requiring explicit confirmation before
/// changing. It is unit-tested directly (not only through the public path) for that reason.
/// </summary>
public sealed class DecisionQualityClassifier : IDecisionQualityClassifier
{
    public const decimal ExcellentThreshold = 0.85m;
    public const decimal GoodThreshold = 0.65m;
    public const decimal NeutralThreshold = 0.45m;
    public const decimal QuestionableThreshold = 0.25m;
    public const decimal BadThreshold = 0.10m;
    // below BadThreshold => Critical

    public const decimal HighObservableSuccessOverrideThreshold = 0.60m;

    public DecisionQuality Classify(Confidence observableScore, Confidence classificationConfidence)
    {
        var level = LevelForScore(observableScore.Value);
        level = ApplyHighObservableSuccessGuard(level, observableScore.Value);
        return new DecisionQuality(level, classificationConfidence);
    }

    private static DecisionQualityLevel LevelForScore(decimal score) => score switch
    {
        _ when score >= ExcellentThreshold => DecisionQualityLevel.Excellent,
        _ when score >= GoodThreshold => DecisionQualityLevel.Good,
        _ when score >= NeutralThreshold => DecisionQualityLevel.Neutral,
        _ when score >= QuestionableThreshold => DecisionQualityLevel.Questionable,
        _ when score >= BadThreshold => DecisionQualityLevel.Bad,
        _ => DecisionQualityLevel.Critical,
    };

    /// <summary>Never let a high observable-probability decision resolve to Bad or Critical — see the class doc comment.</summary>
    public static DecisionQualityLevel ApplyHighObservableSuccessGuard(DecisionQualityLevel level, decimal observableScore)
    {
        if (observableScore < HighObservableSuccessOverrideThreshold)
        {
            return level;
        }

        return level is DecisionQualityLevel.Bad or DecisionQualityLevel.Critical
            ? DecisionQualityLevel.Questionable
            : level;
    }
}
