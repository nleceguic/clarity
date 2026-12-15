using Clarity.Analysis.Decisions.Models;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Tests.Errors;

internal static class ErrorTestFixtures
{
    public static DetectedDecisionPoint Candidate(DecisionPointType type, long timestampMs, int? relatedEnemyParticipantId = null) => new()
    {
        Type = type,
        TimestampMs = timestampMs,
        ActionDescription = "test-action",
        RelatedEnemyParticipantId = relatedEnemyParticipantId,
    };

    public static DecisionScoreResult Score(decimal observable, decimal trueState, decimal confidence, decimal? informationConfidence = null) => new()
    {
        ObservableScore = new Confidence(observable),
        TrueStateScore = new Confidence(trueState),
        Confidence = new Confidence(confidence),
        InformationConfidence = new Confidence(informationConfidence ?? confidence),
        RiskReward = new RiskRewardBreakdown { Risk = 1m - observable, Reward = 0.5m, OpportunityCost = 0.3m },
        Alternatives = [],
    };

    public static DecisionQuality Quality(DecisionQualityLevel level, decimal confidence = 0.70m) =>
        new(level, new Confidence(confidence));
}
