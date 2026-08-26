using Clarity.Analysis.Errors;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;
using static Clarity.Analysis.Tests.Errors.ErrorTestFixtures;

namespace Clarity.Analysis.Tests.Errors;

/// <summary>
/// Mirrors <see cref="ErrorClassifierTests"/> exactly — same test count class, same rigor, same
/// primary/overlay/independent-axis coverage — per Principle 6's explicit requirement that strengths
/// be identified as aggressively as weaknesses (Phase 10's instruction: "hold this engine to the
/// identical standard of evidence and testing as ErrorClassifier").
/// </summary>
public sealed class StrengthClassifierTests
{
    private readonly StrengthClassifier _classifier = new();

    [Theory]
    [InlineData(DecisionPointType.Gank, "StrongGank")]
    [InlineData(DecisionPointType.Countergank, "StrongCountergank")]
    [InlineData(DecisionPointType.Invade, "StrongInvade")]
    [InlineData(DecisionPointType.Counterjungle, "StrongCounterjungle")]
    [InlineData(DecisionPointType.ObjectiveContest, "StrongObjectiveContest")]
    [InlineData(DecisionPointType.Recall, "StrongRecall")]
    [InlineData(DecisionPointType.Reset, "StrongReset")]
    [InlineData(DecisionPointType.Dive, "StrongDive")]
    [InlineData(DecisionPointType.Chase, "StrongChase")]
    [InlineData(DecisionPointType.RotationPathing, "StrongRotationPathing")]
    [InlineData(DecisionPointType.TempoDecision, "StrongTempoDecision")]
    [InlineData(DecisionPointType.ConversionOfAdvantage, "StrongConversionOfAdvantage")]
    public void Classify_GoodDecision_ProducesDocumentedPrimaryCategory(DecisionPointType type, string expectedPrimary)
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(type, 600_000);
        // Moderate confidence + no vision/risk-management triggers keeps this to exactly the primary
        // category, isolating the mapping under test from the overlay rules (mirrors the equivalent
        // ErrorClassifier test).
        var score = Score(observable: 0.70m, trueState: 0.70m, confidence: 0.65m);
        var quality = Quality(DecisionQualityLevel.Good, confidence: 0.65m);

        var strengths = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Contains(strengths, s => s.Category == expectedPrimary);
    }

    [Theory]
    [InlineData(DecisionQualityLevel.Neutral)]
    [InlineData(DecisionQualityLevel.Questionable)]
    [InlineData(DecisionQualityLevel.Bad)]
    [InlineData(DecisionQualityLevel.Critical)]
    public void Classify_NonGoodQuality_ProducesNoDecisionAxisStrengths(DecisionQualityLevel level)
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Gank, 600_000);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.90m);
        var quality = Quality(level, confidence: 0.90m);

        var strengths = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Empty(strengths);
    }

    [Fact]
    public void Classify_HighConfidenceGoodDecision_AddsInformedMapReadingOverlay()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Gank, 600_000);
        var score = Score(observable: 0.70m, trueState: 0.70m, confidence: 0.80m); // above the 0.70 threshold
        var quality = Quality(DecisionQualityLevel.Good, confidence: 0.80m);

        var strengths = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Contains(strengths, s => s.Category == "InformedMapReading");
    }

    [Fact]
    public void Classify_ModerateConfidenceGoodDecision_DoesNotAddInformedMapReadingOverlay()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Gank, 600_000);
        var score = Score(observable: 0.70m, trueState: 0.70m, confidence: 0.65m);
        var quality = Quality(DecisionQualityLevel.Good, confidence: 0.65m);

        var strengths = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.DoesNotContain(strengths, s => s.Category == "InformedMapReading");
    }

    [Fact]
    public void Classify_ChaseWithBothScoresHigh_AddsGoodRiskManagementOverlay()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Chase, 600_000, relatedEnemyParticipantId: 7);
        var score = Score(observable: 0.70m, trueState: 0.70m, confidence: 0.65m); // both above the 0.65 threshold
        var quality = Quality(DecisionQualityLevel.Good, confidence: 0.65m);

        var strengths = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Contains(strengths, s => s.Category == "GoodRiskManagement");
    }

    [Fact]
    public void Classify_ChaseWithTrueStateLowerThanObservable_DoesNotAddGoodRiskManagementOverlay()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Chase, 600_000, relatedEnemyParticipantId: 7);
        var score = Score(observable: 0.70m, trueState: 0.40m, confidence: 0.65m); // true state below threshold
        var quality = Quality(DecisionQualityLevel.Good, confidence: 0.65m);

        var strengths = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.DoesNotContain(strengths, s => s.Category == "GoodRiskManagement");
    }

    [Fact]
    public void Classify_CombatDecisionWithRecentOwnWard_AddsVisionSupportedPlayOverlay()
    {
        var timeline = Timeline([], [Ward(580_000, creatorId: 1)]);
        var candidate = Candidate(DecisionPointType.Gank, 600_000);
        var score = Score(observable: 0.70m, trueState: 0.70m, confidence: 0.65m);
        var quality = Quality(DecisionQualityLevel.Good, confidence: 0.65m);

        var strengths = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Contains(strengths, s => s.Category == "VisionSupportedPlay");
    }

    [Fact]
    public void Classify_CombatDecisionWithNoRecentWard_DoesNotAddVisionSupportedPlayOverlay()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Gank, 600_000);
        var score = Score(observable: 0.70m, trueState: 0.70m, confidence: 0.65m);
        var quality = Quality(DecisionQualityLevel.Good, confidence: 0.65m);

        var strengths = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.DoesNotContain(strengths, s => s.Category == "VisionSupportedPlay");
    }

    /// <summary>
    /// Compound-strength mirror of the error engine's compound test: a single well-informed, vision-
    /// supported objective contest should stack multiple categories. ObjectiveContest is the one
    /// decision type that is both vision-sensitive and risk-management-sensitive, so all three
    /// overlays can genuinely co-fire alongside the primary category.
    /// </summary>
    [Fact]
    public void Classify_InformedVisionSupportedGoodRiskObjectiveContest_ProducesMultipleCompoundCategories()
    {
        var timeline = Timeline([], [Ward(580_000, creatorId: 1)]);
        var candidate = Candidate(DecisionPointType.ObjectiveContest, 600_000);
        var score = Score(observable: 0.80m, trueState: 0.75m, confidence: 0.80m);
        var quality = Quality(DecisionQualityLevel.Excellent, confidence: 0.80m);

        var strengths = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.True(strengths.Count >= 4, $"expected at least 4 compound strength categories, got {strengths.Count}");
        Assert.Contains(strengths, s => s.Category == "StrongObjectiveContest");
        Assert.Contains(strengths, s => s.Category == "InformedMapReading");
        Assert.Contains(strengths, s => s.Category == "GoodRiskManagement");
        Assert.Contains(strengths, s => s.Category == "VisionSupportedPlay");
    }

    [Fact]
    public void ClassifyJungleClearEfficiency_JungleRoleWithFastClear_ProducesEfficientJungleClearStrength()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(60_000, 3000, 3000, jungleMinionsKilled: 0),
            Frame(120_000, 3200, 3200, jungleMinionsKilled: 3)); // 3 camps within 60s
        var timeline = Timeline([jungler], []);

        var strengths = _classifier.ClassifyJungleClearEfficiency(timeline, participantId: 1);

        Assert.Contains(strengths, s => s.Category == "EfficientJungleClear");
    }

    [Fact]
    public void ClassifyJungleClearEfficiency_SlowClear_ProducesNoStrength()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(60_000, 3000, 3000, jungleMinionsKilled: 0),
            Frame(120_000, 3200, 3200, jungleMinionsKilled: 1)); // only 1 camp — below the delta threshold
        var timeline = Timeline([jungler], []);

        var strengths = _classifier.ClassifyJungleClearEfficiency(timeline, participantId: 1);

        Assert.Empty(strengths);
    }

    [Fact]
    public void ClassifyJungleClearEfficiency_NonJungleObserver_ProducesNoStrength()
    {
        var midLaner = Series(
            1, 100, "MIDDLE", "Ahri",
            Frame(60_000, 3000, 3000, jungleMinionsKilled: 0),
            Frame(120_000, 3200, 3200, jungleMinionsKilled: 3));
        var timeline = Timeline([midLaner], []);

        var strengths = _classifier.ClassifyJungleClearEfficiency(timeline, participantId: 1);

        Assert.Empty(strengths);
    }

    [Fact]
    public void Classify_EveryStrengthRecord_CarriesEvidenceAndConfidence()
    {
        var timeline = Timeline([], [Ward(580_000, creatorId: 1)]);
        var candidate = Candidate(DecisionPointType.Chase, 600_000, relatedEnemyParticipantId: 7);
        var score = Score(observable: 0.80m, trueState: 0.75m, confidence: 0.80m);
        var quality = Quality(DecisionQualityLevel.Excellent, confidence: 0.80m);

        var strengths = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.NotEmpty(strengths);
        Assert.All(strengths, s =>
        {
            Assert.NotEmpty(s.EvidenceEventIds);
            Assert.InRange(s.Confidence.Value, 0m, 1m);
        });
    }
}
