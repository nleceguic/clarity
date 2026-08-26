using Clarity.Analysis.Decisions;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class DecisionQualityClassifierTests
{
    private readonly DecisionQualityClassifier _classifier = new();

    [Theory]
    [InlineData(0.90, DecisionQualityLevel.Excellent)]
    [InlineData(0.70, DecisionQualityLevel.Good)]
    [InlineData(0.50, DecisionQualityLevel.Neutral)]
    [InlineData(0.30, DecisionQualityLevel.Questionable)]
    [InlineData(0.15, DecisionQualityLevel.Bad)]
    [InlineData(0.02, DecisionQualityLevel.Critical)]
    public void Classify_ScoreBands_MapToExpectedLevel(double score, DecisionQualityLevel expected)
    {
        var result = _classifier.Classify(new Confidence((decimal)score), new Confidence(0.7m));

        Assert.Equal(expected, result.Level);
    }

    [Fact]
    public void Classify_NeverReadsAnOutcomeParameter_BecauseNoneExistsOnTheSignature()
    {
        // Documents the primary safeguard (Spec §14.3): there is no outcome/result parameter for a
        // caller to accidentally wire in. This test exists so a future signature change that adds one
        // is caught in review, not just by convention.
        var method = typeof(IDecisionQualityClassifier).GetMethod(nameof(IDecisionQualityClassifier.Classify))!;

        Assert.Equal(2, method.GetParameters().Length);
        Assert.All(method.GetParameters(), p => Assert.Equal(typeof(Confidence), p.ParameterType));
    }

    [Theory]
    [InlineData(DecisionQualityLevel.Bad)]
    [InlineData(DecisionQualityLevel.Critical)]
    public void ApplyHighObservableSuccessGuard_HighScoreWithLowLevel_ClampsToQuestionable(DecisionQualityLevel rawLevel)
    {
        var guarded = DecisionQualityClassifier.ApplyHighObservableSuccessGuard(
            rawLevel, DecisionQualityClassifier.HighObservableSuccessOverrideThreshold);

        Assert.Equal(DecisionQualityLevel.Questionable, guarded);
    }

    [Fact]
    public void ApplyHighObservableSuccessGuard_LowScore_LeavesLevelUnchanged()
    {
        var guarded = DecisionQualityClassifier.ApplyHighObservableSuccessGuard(
            DecisionQualityLevel.Critical, DecisionQualityClassifier.HighObservableSuccessOverrideThreshold - 0.01m);

        Assert.Equal(DecisionQualityLevel.Critical, guarded);
    }

    [Fact]
    public void ApplyHighObservableSuccessGuard_HighScoreWithAlreadyGoodLevel_LeavesLevelUnchanged()
    {
        var guarded = DecisionQualityClassifier.ApplyHighObservableSuccessGuard(
            DecisionQualityLevel.Good, DecisionQualityClassifier.HighObservableSuccessOverrideThreshold);

        Assert.Equal(DecisionQualityLevel.Good, guarded);
    }
}
