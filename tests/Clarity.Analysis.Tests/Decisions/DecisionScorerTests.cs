using Clarity.Analysis.Decisions;
using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Knowledge.Models;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class DecisionScorerTests
{
    private readonly DecisionScorer _scorer = new();

    private static KnowledgeObservation JunglerObservation(long timestamp, KnowledgeState state, string? region) => new()
    {
        Timestamp = timestamp,
        Subject = PlayerKnowledgeEngine.EnemyJunglerPositionSubject,
        Observation = new ObservationState(state, InformationSource.Vision, new Confidence(1.0m)),
        Details = new Dictionary<string, object?> { ["region"] = region },
    };

    [Fact]
    public void ScoreDecision_Gank_MoreAlliesInTheKill_ScoresHigherThanSoloGank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000));
        var enemyMid = Series(6, 200, "MIDDLE", "Ahri", Frame(600_000, 5100, 5100));
        var timeline = Timeline([jungler, enemyMid], []);

        var solo = new DetectedDecisionPoint
        {
            Type = DecisionPointType.Gank,
            TimestampMs = 600_000,
            ActionDescription = "x",
            RelatedEnemyParticipantId = 6,
            Details = new Dictionary<string, object?> { ["allyCount"] = 1 },
        };
        var twoVOne = solo with { Details = new Dictionary<string, object?> { ["allyCount"] = 2 } };

        var soloResult = _scorer.ScoreDecision(timeline, 1, solo, []);
        var twoVOneResult = _scorer.ScoreDecision(timeline, 1, twoVOne, []);

        Assert.True(twoVOneResult.ObservableScore.Value > soloResult.ObservableScore.Value);
    }

    [Fact]
    public void ScoreDecision_LowerDetectionConfidence_LowersConfidenceOnly()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000));
        var enemyMid = Series(6, 200, "MIDDLE", "Ahri", Frame(600_000, 5100, 5100));
        var timeline = Timeline([jungler, enemyMid], []);
        var knowledge = new[] { JunglerObservation(600_000, KnowledgeState.Observed, "BOTTOM_LANE") };
        var certain = new DetectedDecisionPoint
        {
            Type = DecisionPointType.Gank,
            TimestampMs = 600_000,
            ActionDescription = "x",
            RelatedEnemyParticipantId = 6,
            Details = new Dictionary<string, object?> { ["allyCount"] = 1 },
        };
        var uncertain = certain with { DetectionConfidence = 0.50m };

        var certainResult = _scorer.ScoreDecision(timeline, 1, certain, knowledge);
        var uncertainResult = _scorer.ScoreDecision(timeline, 1, uncertain, knowledge);

        Assert.Equal(certainResult.ObservableScore, uncertainResult.ObservableScore);
        Assert.Equal(certainResult.TrueStateScore, uncertainResult.TrueStateScore);
        Assert.Equal(certainResult.InformationConfidence, uncertainResult.InformationConfidence);
        Assert.Equal(certainResult.Confidence, certainResult.InformationConfidence);
        Assert.Equal(0.38m, uncertainResult.Confidence.Value); // 0.75 information x 0.50 detection, rounded
    }

    [Fact]
    public void ScoreDecision_Gank_UnknownEnemyJunglerLocation_IsTreatedAsNeutralNotPenalized()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 13000));
        var enemyMid = Series(6, 200, "MIDDLE", "Ahri", Frame(600_000, 5100, 13100));
        var timeline = Timeline([jungler, enemyMid], []);
        var candidate = new DetectedDecisionPoint
        {
            Type = DecisionPointType.Gank,
            TimestampMs = 600_000,
            ActionDescription = "x",
            RelatedEnemyParticipantId = 6,
            Details = new Dictionary<string, object?> { ["allyCount"] = 1 },
        };

        var result = _scorer.ScoreDecision(timeline, 1, candidate, []);

        // Base 0.50 + AllyBonus(0, since allyCount=1) + 0 (unknown, neutral for Gank) == 0.50
        Assert.Equal(0.50m, result.ObservableScore.Value);
    }

    [Fact]
    public void ScoreDecision_Invade_UnknownEnemyJunglerLocation_IsPenalizedAsBlindRisk()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(90_000, 10000, 10000));
        var timeline = Timeline([jungler], []);
        var candidate = new DetectedDecisionPoint
        {
            Type = DecisionPointType.Invade,
            TimestampMs = 90_000,
            ActionDescription = "x",
        };

        var result = _scorer.ScoreDecision(timeline, 1, candidate, []);

        Assert.True(result.ObservableScore.Value < DecisionScorer.BaseScore);
    }

    [Fact]
    public void ScoreDecision_ObservableScore_UsesOnlyKnowledgeState_NotGroundTruthEnemyPosition()
    {
        // Ground truth: enemy jungler is actually right next to the lane (should be a big true-state
        // penalty), but the observer's knowledge says LastKnown far away — observable score must
        // reflect only the knowledge-state input, not the real position.
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 13000));
        var enemyMid = Series(6, 200, "MIDDLE", "Ahri", Frame(600_000, 5100, 13100));
        var enemyJungler = Series(2, 200, "JUNGLE", "Lee Sin", Frame(600_000, 5150, 13150)); // right next to the gank
        var timeline = Timeline([jungler, enemyMid, enemyJungler], []);
        var candidate = new DetectedDecisionPoint
        {
            Type = DecisionPointType.Gank,
            TimestampMs = 600_000,
            ActionDescription = "x",
            RelatedEnemyParticipantId = 6,
            Details = new Dictionary<string, object?> { ["allyCount"] = 1 },
        };
        var knowledge = new[] { JunglerObservation(600_000, KnowledgeState.LastKnown, region: "BOTTOM_LANE") };

        var result = _scorer.ScoreDecision(timeline, 1, candidate, knowledge);

        Assert.True(result.ObservableScore.Value > result.TrueStateScore.Value);
    }

    [Fact]
    public void ScoreDecision_Recall_SufficientGold_ScoresHigherThanInsufficientGold()
    {
        var midLaner = Series(1, 100, "MIDDLE", "Ahri", Frame(600_000, 1000, 1000, currentGold: 1500));
        var poorMidLaner = Series(1, 100, "MIDDLE", "Ahri", Frame(600_000, 1000, 1000, currentGold: 200));
        var richTimeline = Timeline([midLaner], []);
        var poorTimeline = Timeline([poorMidLaner], []);
        var candidate = new DetectedDecisionPoint { Type = DecisionPointType.Recall, TimestampMs = 600_000, ActionDescription = "x" };

        var richResult = _scorer.ScoreDecision(richTimeline, 1, candidate, []);
        var poorResult = _scorer.ScoreDecision(poorTimeline, 1, candidate, []);

        Assert.True(richResult.ObservableScore.Value > poorResult.ObservableScore.Value);
    }

    [Fact]
    public void ScoreDecision_AlwaysReturnsAtLeastOneAlternativeWithConfidence()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000));
        var enemyMid = Series(6, 200, "MIDDLE", "Ahri", Frame(600_000, 5100, 5100));
        var timeline = Timeline([jungler, enemyMid], []);
        var candidate = new DetectedDecisionPoint
        {
            Type = DecisionPointType.Gank,
            TimestampMs = 600_000,
            ActionDescription = "x",
            RelatedEnemyParticipantId = 6,
        };

        var result = _scorer.ScoreDecision(timeline, 1, candidate, []);

        Assert.NotEmpty(result.Alternatives);
        Assert.All(result.Alternatives, a => Assert.InRange(a.Confidence.Value, 0m, 1m));
    }
}
