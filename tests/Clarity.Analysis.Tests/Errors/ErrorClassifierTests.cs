using Clarity.Analysis.Errors;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;
using static Clarity.Analysis.Tests.Errors.ErrorTestFixtures;

namespace Clarity.Analysis.Tests.Errors;

public sealed class ErrorClassifierTests
{
    private readonly ErrorClassifier _classifier = new();

    [Theory]
    [InlineData(DecisionPointType.Gank, ErrorTaxonomyCode.GankError)]
    [InlineData(DecisionPointType.Countergank, ErrorTaxonomyCode.GankError)]
    [InlineData(DecisionPointType.Invade, ErrorTaxonomyCode.GankError)]
    [InlineData(DecisionPointType.Counterjungle, ErrorTaxonomyCode.GankError)]
    [InlineData(DecisionPointType.ObjectiveContest, ErrorTaxonomyCode.ObjectiveError)]
    [InlineData(DecisionPointType.Recall, ErrorTaxonomyCode.ResetError)]
    [InlineData(DecisionPointType.Reset, ErrorTaxonomyCode.ResetError)]
    [InlineData(DecisionPointType.Dive, ErrorTaxonomyCode.PositioningError)]
    [InlineData(DecisionPointType.Chase, ErrorTaxonomyCode.Chase)]
    [InlineData(DecisionPointType.RotationPathing, ErrorTaxonomyCode.ResourceAllocationError)]
    [InlineData(DecisionPointType.TempoDecision, ErrorTaxonomyCode.TempoError)]
    [InlineData(DecisionPointType.ConversionOfAdvantage, ErrorTaxonomyCode.AdvantageConversionError)]
    public void Classify_BadDecision_ProducesDocumentedPrimaryTaxonomyCode(DecisionPointType type, ErrorTaxonomyCode expectedPrimary)
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(type, 600_000);
        // High confidence + no death + not a Reset/vision/overforce-triggering setup keeps this to
        // exactly the primary code, isolating the mapping under test from the overlay rules.
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.90m);
        var quality = Quality(DecisionQualityLevel.Bad, confidence: 0.90m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Contains(errors, e => e.TaxonomyCode == expectedPrimary);
    }

    [Theory]
    [InlineData(DecisionQualityLevel.Neutral)]
    [InlineData(DecisionQualityLevel.Good)]
    [InlineData(DecisionQualityLevel.Excellent)]
    public void Classify_NonBadQuality_ProducesNoDecisionAxisErrors(DecisionQualityLevel level)
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Gank, 600_000);
        var score = Score(observable: 0.50m, trueState: 0.50m, confidence: 0.90m);
        var quality = Quality(level, confidence: 0.90m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.DoesNotContain(errors, e => e.TaxonomyCode != ErrorTaxonomyCode.MechanicalError);
    }

    [Fact]
    public void Classify_LowConfidenceBadDecision_AddsInformationErrorOverlay()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Recall, 600_000);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.40m); // below the 0.60 threshold
        var quality = Quality(DecisionQualityLevel.Bad, confidence: 0.40m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Contains(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.InformationError);
    }

    [Fact]
    public void Classify_HighConfidenceBadDecision_DoesNotAddInformationErrorOverlay()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Recall, 600_000);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.90m);
        var quality = Quality(DecisionQualityLevel.Bad, confidence: 0.90m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.DoesNotContain(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.InformationError);
    }

    [Fact]
    public void Classify_LowConfidenceFromDetectionOnly_DoesNotAddInformationErrorOverlay()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Gank, 600_000);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.40m, informationConfidence: 0.75m);
        var quality = Quality(DecisionQualityLevel.Questionable, confidence: 0.40m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.DoesNotContain(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.InformationError);
    }

    [Fact]
    public void Classify_CombatDecisionWithNoRecentWard_AddsVisionErrorOverlay()
    {
        var timeline = Timeline([], []); // no WardPlacedEvent at all
        var candidate = Candidate(DecisionPointType.Gank, 600_000);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.90m);
        var quality = Quality(DecisionQualityLevel.Bad, confidence: 0.90m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Contains(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.VisionError);
    }

    [Fact]
    public void Classify_CombatDecisionWithRecentOwnWard_DoesNotAddVisionErrorOverlay()
    {
        var timeline = Timeline([], [Ward(580_000, creatorId: 1)]);
        var candidate = Candidate(DecisionPointType.Gank, 600_000);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.90m);
        var quality = Quality(DecisionQualityLevel.Bad, confidence: 0.90m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.DoesNotContain(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.VisionError);
    }

    [Fact]
    public void Classify_ChaseWithTrueStateFarWorseThanObservable_AddsOverforceGreedOverlay()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Chase, 600_000, relatedEnemyParticipantId: 7);
        var score = Score(observable: 0.60m, trueState: 0.30m, confidence: 0.90m); // 0.30 delta, well over the 0.20 threshold
        var quality = Quality(DecisionQualityLevel.Questionable, confidence: 0.90m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Contains(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.OverforceGreed);
    }

    [Fact]
    public void Classify_ResetWithLowGold_AddsPathingErrorOverlay()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000, currentGold: 200));
        var timeline = Timeline([jungler], []);
        var candidate = Candidate(DecisionPointType.Reset, 600_000);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.90m);
        var quality = Quality(DecisionQualityLevel.Bad, confidence: 0.90m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Contains(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.PathingError);
    }

    [Fact]
    public void Classify_ResetWithSufficientGold_DoesNotAddPathingErrorOverlay()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000, currentGold: 2000));
        var timeline = Timeline([jungler], []);
        var candidate = Candidate(DecisionPointType.Reset, 600_000);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.90m);
        var quality = Quality(DecisionQualityLevel.Bad, confidence: 0.90m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.DoesNotContain(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.PathingError);
    }

    /// <summary>
    /// THE required separation test (Phase 10): a correctly-decided engage (high observable score,
    /// classified Good — not Bad/Critical/Questionable) that the observer nonetheless dies shortly
    /// after must classify purely as MechanicalError, never as an error on the engage decision itself.
    /// </summary>
    [Fact]
    public void Classify_SoundDecisionFollowedByObserverDeath_ClassifiesAsMechanicalErrorOnly()
    {
        var timeline = Timeline([], [Kill(610_000, killerId: 7, victimId: 1)]); // observer dies 10s after the decision
        var candidate = Candidate(DecisionPointType.Gank, 600_000, relatedEnemyParticipantId: 7);
        var score = Score(observable: 0.80m, trueState: 0.80m, confidence: 0.75m);
        var quality = Quality(DecisionQualityLevel.Good, confidence: 0.75m); // the decision itself was Good

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        var error = Assert.Single(errors);
        Assert.Equal(ErrorTaxonomyCode.MechanicalError, error.TaxonomyCode);
        Assert.DoesNotContain(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.GankError);
    }

    [Fact]
    public void Classify_SoundDecisionWithNoSubsequentDeath_ProducesNoMechanicalError()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Gank, 600_000, relatedEnemyParticipantId: 7);
        var score = Score(observable: 0.80m, trueState: 0.80m, confidence: 0.75m);
        var quality = Quality(DecisionQualityLevel.Good, confidence: 0.75m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.Empty(errors);
    }

    [Fact]
    public void Classify_LowObservableDecisionWithSubsequentDeath_DoesNotProduceMechanicalError()
    {
        // The decision itself was poor (observable well under the 0.65 threshold) — a death here is
        // attributable to the decision, not to execution, so MechanicalError must not fire.
        var timeline = Timeline([], [Kill(610_000, killerId: 7, victimId: 1)]);
        var candidate = Candidate(DecisionPointType.Gank, 600_000, relatedEnemyParticipantId: 7);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.90m);
        var quality = Quality(DecisionQualityLevel.Bad, confidence: 0.90m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.DoesNotContain(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.MechanicalError);
    }

    /// <summary>Compound-error requirement (Phase 10): a single decision point genuinely warrants more than one Error record.</summary>
    [Fact]
    public void Classify_LowConfidenceGankWithNoWard_ProducesMultipleCompoundErrorCodes()
    {
        var timeline = Timeline([], []); // no ward at all
        var candidate = Candidate(DecisionPointType.Gank, 600_000, relatedEnemyParticipantId: 7);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.40m); // low confidence too
        var quality = Quality(DecisionQualityLevel.Bad, confidence: 0.40m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.True(errors.Count >= 3, $"expected at least 3 compound error codes, got {errors.Count}");
        Assert.Contains(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.GankError);
        Assert.Contains(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.InformationError);
        Assert.Contains(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.VisionError);
    }

    [Fact]
    public void Classify_EveryErrorRecord_CarriesEvidenceAndConfidence()
    {
        var timeline = Timeline([], []);
        var candidate = Candidate(DecisionPointType.Gank, 600_000, relatedEnemyParticipantId: 7);
        var score = Score(observable: 0.30m, trueState: 0.30m, confidence: 0.40m);
        var quality = Quality(DecisionQualityLevel.Bad, confidence: 0.40m);

        var errors = _classifier.Classify(timeline, participantId: 1, candidate, score, quality);

        Assert.NotEmpty(errors);
        Assert.All(errors, e =>
        {
            Assert.NotEmpty(e.EvidenceEventIds);
            Assert.InRange(e.Confidence.Value, 0m, 1m);
        });
    }
}
