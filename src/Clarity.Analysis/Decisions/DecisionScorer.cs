using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Knowledge.Models;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Spec §14.2/REQ-DEC-002 three-level scoring. Every factor below is a named, documented constant —
/// no magic numbers — and every formula is a pure function of either <c>knowledgeObservations</c>
/// (observable) or the ground-truth <c>timeline</c> (true-state). Critically: nothing in this class
/// ever reads whether the decision's actual outcome was good or bad (the Domain's
/// <see cref="Clarity.Domain.Entities.DecisionPoint"/> doesn't even model a Result field) — that is
/// the primary mechanism satisfying Principle 1 (decision quality != outcome, Spec §14.3). See
/// <see cref="DecisionQualityClassifier"/> for the second, explicit safeguard.
/// </summary>
public sealed class DecisionScorer : IDecisionScorer
{
    public const decimal BaseScore = 0.50m;
    public const decimal AllyPerHeadBonus = 0.15m;
    public const int MaxAllyBonusHeads = 3;
    public const decimal EnemyJunglerSafeBonus = 0.15m;
    public const decimal EnemyJunglerThreatPenalty = 0.15m;
    public const decimal UnknownJunglerBlindPenalty = 0.15m;
    public const decimal GoldSufficiencyBonus = 0.10m;
    public const int GoldSufficiencyThresholdGold = 1000;
    public const decimal ScoreFloor = 0.05m;
    public const decimal ScoreCeiling = 0.95m;
    public const decimal HighClassificationConfidence = 0.75m;
    public const decimal LowClassificationConfidence = 0.55m;
    public const decimal HighBaseVisitClassificationConfidence = 0.70m;
    public const decimal LowBaseVisitClassificationConfidence = 0.50m;

    public DecisionScoreResult ScoreDecision(
        ReconstructedTimeline timeline,
        int participantId,
        DetectedDecisionPoint candidate,
        IReadOnlyList<KnowledgeObservation> knowledgeObservations) => candidate.Type switch
        {
            DecisionPointType.Gank => ScoreCombatDecision(
                timeline, participantId, candidate, knowledgeObservations,
                allyCount: GetAllyCount(candidate), referenceRegion: RegionOfVictim(timeline, candidate),
                unknownJunglerIsRisky: false, reward: 0.60m, opportunityCost: 0.40m,
                alternatives: AlternativeRuleLibrary.ForGank()),

            DecisionPointType.Invade => ScoreCombatDecision(
                timeline, participantId, candidate, knowledgeObservations,
                allyCount: AllyCountNear(timeline, participantId, candidate.TimestampMs),
                referenceRegion: RegionOfObserver(timeline, participantId, candidate.TimestampMs),
                unknownJunglerIsRisky: true, reward: 0.50m, opportunityCost: 0.50m,
                alternatives: AlternativeRuleLibrary.ForInvade()),

            DecisionPointType.ObjectiveContest => ScoreCombatDecision(
                timeline, participantId, candidate, knowledgeObservations,
                allyCount: AllyCountNear(timeline, participantId, candidate.TimestampMs),
                referenceRegion: RegionOfObserver(timeline, participantId, candidate.TimestampMs),
                unknownJunglerIsRisky: false, reward: 0.80m, opportunityCost: 0.30m,
                alternatives: AlternativeRuleLibrary.ForObjectiveContest()),

            DecisionPointType.Recall => ScoreBaseVisit(
                timeline, participantId, candidate, knowledgeObservations,
                reward: 0.30m, opportunityCost: 0.20m, alternatives: AlternativeRuleLibrary.ForRecall()),

            DecisionPointType.Reset => ScoreBaseVisit(
                timeline, participantId, candidate, knowledgeObservations,
                reward: 0.35m, opportunityCost: 0.15m, alternatives: AlternativeRuleLibrary.ForReset()),

            DecisionPointType.Countergank => ScoreCombatDecision(
                timeline, participantId, candidate, knowledgeObservations,
                allyCount: GetAllyCount(candidate), referenceRegion: RegionOfVictim(timeline, candidate),
                unknownJunglerIsRisky: false, reward: 0.65m, opportunityCost: 0.35m,
                alternatives: AlternativeRuleLibrary.ForCountergank()),

            DecisionPointType.Counterjungle => ScoreCombatDecision(
                timeline, participantId, candidate, knowledgeObservations,
                allyCount: AllyCountNear(timeline, participantId, candidate.TimestampMs),
                referenceRegion: RegionOfObserver(timeline, participantId, candidate.TimestampMs),
                unknownJunglerIsRisky: true, reward: 0.55m, opportunityCost: 0.45m,
                alternatives: AlternativeRuleLibrary.ForCounterjungle()),

            DecisionPointType.Dive => ScoreCombatDecision(
                timeline, participantId, candidate, knowledgeObservations,
                allyCount: GetAllyCount(candidate), referenceRegion: RegionOfVictim(timeline, candidate),
                unknownJunglerIsRisky: true, reward: 0.70m, opportunityCost: 0.40m,
                alternatives: AlternativeRuleLibrary.ForDive()),

            DecisionPointType.Chase => ScoreCombatDecision(
                timeline, participantId, candidate, knowledgeObservations,
                allyCount: GetAllyCount(candidate), referenceRegion: RegionOfVictim(timeline, candidate),
                unknownJunglerIsRisky: true, reward: 0.45m, opportunityCost: 0.50m,
                alternatives: AlternativeRuleLibrary.ForChase()),

            DecisionPointType.RotationPathing => ScoreMapDecision(
                timeline, participantId, candidate, knowledgeObservations,
                reward: 0.45m, opportunityCost: 0.30m, alternatives: AlternativeRuleLibrary.ForRotationPathing()),

            DecisionPointType.TempoDecision => ScoreMapDecision(
                timeline, participantId, candidate, knowledgeObservations,
                reward: 0.50m, opportunityCost: 0.35m, alternatives: AlternativeRuleLibrary.ForTempoDecision()),

            DecisionPointType.ConversionOfAdvantage => ScoreMapDecision(
                timeline, participantId, candidate, knowledgeObservations,
                reward: 0.65m, opportunityCost: 0.30m, alternatives: AlternativeRuleLibrary.ForConversionOfAdvantage()),

            _ => throw new NotSupportedException($"Decision type {candidate.Type} is out of scope for the MVP Decision Engine."),
        };

    /// <summary>
    /// Shared model for Gank/Invade/ObjectiveContest: <c>BaseScore + ally-headcount bonus +
    /// enemy-jungler-safety factor</c>. Ally headcount comes from Self/Teammate observation, which
    /// Spec §13.2 treats as always fully known — so it contributes identically to both the observable
    /// and true-state scores; only the enemy-jungler-safety factor differs between them, since that is
    /// exactly the information the Knowledge Engine (Phase 8) filters.
    /// </summary>
    private static DecisionScoreResult ScoreCombatDecision(
        ReconstructedTimeline timeline, int participantId, DetectedDecisionPoint candidate,
        IReadOnlyList<KnowledgeObservation> knowledgeObservations, int allyCount, string referenceRegion,
        bool unknownJunglerIsRisky, decimal reward, decimal opportunityCost, IReadOnlyList<ScoredAlternative> alternatives)
    {
        var observer = GetSeries(timeline, participantId);
        var allyBonus = AllyBonus(allyCount);

        var (observableFactor, isUncertain) = EnemyJunglerObservableFactor(
            knowledgeObservations, candidate.TimestampMs, referenceRegion, unknownJunglerIsRisky);
        var trueStateFactor = EnemyJunglerTrueStateFactor(timeline, observer.TeamId, candidate.TimestampMs, referenceRegion);

        var observable = Clamp(BaseScore + allyBonus + observableFactor);
        var trueState = Clamp(BaseScore + allyBonus + trueStateFactor);
        var classificationConfidence = isUncertain ? LowClassificationConfidence : HighClassificationConfidence;

        return new DecisionScoreResult
        {
            ObservableScore = new Confidence(observable),
            TrueStateScore = new Confidence(trueState),
            Confidence = WithDetection(classificationConfidence, candidate),
            InformationConfidence = new Confidence(classificationConfidence),
            RiskReward = new RiskRewardBreakdown { Risk = 1m - observable, Reward = reward, OpportunityCost = opportunityCost },
            Alternatives = alternatives,
        };
    }

    /// <summary>
    /// Shared model for Recall/Reset: <c>BaseScore + gold-sufficiency factor + enemy-jungler-proximity
    /// safety factor</c>, using the observer's own current region as the reference (self-observation —
    /// always fully known on both branches) rather than a lane/objective region.
    /// </summary>
    private static DecisionScoreResult ScoreBaseVisit(
        ReconstructedTimeline timeline, int participantId, DetectedDecisionPoint candidate,
        IReadOnlyList<KnowledgeObservation> knowledgeObservations, decimal reward, decimal opportunityCost,
        IReadOnlyList<ScoredAlternative> alternatives)
    {
        var observer = GetSeries(timeline, participantId);
        var observerFrame = observer.Frames.LastOrDefault(f => f.Timestamp <= candidate.TimestampMs && f.Position is not null);
        var currentGold = observerFrame?.CurrentGold ?? 0;
        var goldFactor = currentGold >= GoldSufficiencyThresholdGold ? GoldSufficiencyBonus : -GoldSufficiencyBonus;
        var referenceRegion = observerFrame?.Position is null ? "UNKNOWN" : RegionClassifier.Classify(observerFrame.Position);

        var (observableFactor, isUncertain) = EnemyJunglerObservableFactor(
            knowledgeObservations, candidate.TimestampMs, referenceRegion, unknownJunglerIsRisky: false);
        var trueStateFactor = EnemyJunglerTrueStateFactor(timeline, observer.TeamId, candidate.TimestampMs, referenceRegion);

        var observable = Clamp(BaseScore + goldFactor + observableFactor);
        var trueState = Clamp(BaseScore + goldFactor + trueStateFactor);
        var classificationConfidence = isUncertain ? LowBaseVisitClassificationConfidence : HighBaseVisitClassificationConfidence;

        return new DecisionScoreResult
        {
            ObservableScore = new Confidence(observable),
            TrueStateScore = new Confidence(trueState),
            Confidence = WithDetection(classificationConfidence, candidate),
            InformationConfidence = new Confidence(classificationConfidence),
            RiskReward = new RiskRewardBreakdown { Risk = 1m - observable, Reward = reward, OpportunityCost = opportunityCost },
            Alternatives = alternatives,
        };
    }

    /// <summary>
    /// Shared model for the three Phase 9b "broad" map decisions (Rotation/Pathing, Tempo Decision,
    /// Conversion-of-Advantage): <c>BaseScore + enemy-jungler-safety factor</c> at the observer's own
    /// region, with no ally-headcount or gold term — these are solo strategic/positional calls, not
    /// combat-headcount or basing decisions, so those factors from
    /// <see cref="ScoreCombatDecision"/>/<see cref="ScoreBaseVisit"/> don't apply.
    /// </summary>
    private static DecisionScoreResult ScoreMapDecision(
        ReconstructedTimeline timeline, int participantId, DetectedDecisionPoint candidate,
        IReadOnlyList<KnowledgeObservation> knowledgeObservations, decimal reward, decimal opportunityCost,
        IReadOnlyList<ScoredAlternative> alternatives)
    {
        var observer = GetSeries(timeline, participantId);
        var referenceRegion = RegionOfObserver(timeline, participantId, candidate.TimestampMs);

        var (observableFactor, isUncertain) = EnemyJunglerObservableFactor(
            knowledgeObservations, candidate.TimestampMs, referenceRegion, unknownJunglerIsRisky: false);
        var trueStateFactor = EnemyJunglerTrueStateFactor(timeline, observer.TeamId, candidate.TimestampMs, referenceRegion);

        var observable = Clamp(BaseScore + observableFactor);
        var trueState = Clamp(BaseScore + trueStateFactor);
        var classificationConfidence = isUncertain ? LowClassificationConfidence : HighClassificationConfidence;

        return new DecisionScoreResult
        {
            ObservableScore = new Confidence(observable),
            TrueStateScore = new Confidence(trueState),
            Confidence = WithDetection(classificationConfidence, candidate),
            InformationConfidence = new Confidence(classificationConfidence),
            RiskReward = new RiskRewardBreakdown { Risk = 1m - observable, Reward = reward, OpportunityCost = opportunityCost },
            Alternatives = alternatives,
        };
    }

    private static Confidence WithDetection(decimal informationConfidence, DetectedDecisionPoint candidate) =>
        new(Math.Round(informationConfidence * candidate.DetectionConfidence, 2, MidpointRounding.AwayFromZero));

    private static decimal AllyBonus(int allyCount) =>
        Math.Min(Math.Max(allyCount - 1, 0), MaxAllyBonusHeads) * AllyPerHeadBonus;

    /// <summary>
    /// Observable version: looks up the Knowledge Engine's (Phase 8) already-computed
    /// ENEMY_JUNGLER_POSITION observation at this exact timestamp — never re-derives it, staying
    /// strictly within what the participant could reasonably have known (Principle 2/7). Unknown
    /// jungler location is a genuine risk specifically when <paramref name="unknownJunglerIsRisky"/>
    /// (true for Invade — you are blind in enemy territory); for Gank/ObjectiveContest/Recall/Reset it
    /// is treated as neutral, since not knowing the enemy jungler's whereabouts does not inherently
    /// make those actions worse the way invading blind does — a documented per-type judgment call.
    /// </summary>
    private static (decimal factor, bool isUncertain) EnemyJunglerObservableFactor(
        IReadOnlyList<KnowledgeObservation> knowledgeObservations, long timestamp, string referenceRegion, bool unknownJunglerIsRisky)
    {
        var observation = knowledgeObservations.FirstOrDefault(
            o => o.Timestamp == timestamp && o.Subject == PlayerKnowledgeEngine.EnemyJunglerPositionSubject);

        if (observation is null || observation.Observation.State == KnowledgeState.Unknown)
        {
            return (unknownJunglerIsRisky ? -UnknownJunglerBlindPenalty : 0m, true);
        }

        var region = observation.Details?.TryGetValue("region", out var r) == true ? r as string : null;
        var sameRegion = string.Equals(region, referenceRegion, StringComparison.OrdinalIgnoreCase);
        return (sameRegion ? -EnemyJunglerThreatPenalty : EnemyJunglerSafeBonus, false);
    }

    /// <summary>True-state version: reads the enemy jungler's actual ground-truth frame position from the reconstructed timeline directly, bypassing the Knowledge Engine entirely.</summary>
    private static decimal EnemyJunglerTrueStateFactor(
        ReconstructedTimeline timeline, int observerTeamId, long timestamp, string referenceRegion)
    {
        var enemyJungler = timeline.ParticipantFrameSeries.FirstOrDefault(
            s => s.TeamId != observerTeamId && string.Equals(s.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase));
        var frame = enemyJungler?.Frames.LastOrDefault(f => f.Timestamp <= timestamp && f.Position is not null);
        if (frame?.Position is null)
        {
            return 0m;
        }

        var region = RegionClassifier.Classify(frame.Position);
        return string.Equals(region, referenceRegion, StringComparison.OrdinalIgnoreCase) ? -EnemyJunglerThreatPenalty : EnemyJunglerSafeBonus;
    }

    private static int GetAllyCount(DetectedDecisionPoint candidate) =>
        candidate.Details?.TryGetValue("allyCount", out var v) == true && v is int count ? count : 1;

    private static string RegionOfVictim(ReconstructedTimeline timeline, DetectedDecisionPoint candidate)
    {
        var victim = candidate.RelatedEnemyParticipantId is int id
            ? timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == id)
            : null;
        var frame = victim?.Frames.LastOrDefault(f => f.Timestamp <= candidate.TimestampMs && f.Position is not null);
        return frame?.Position is null ? "UNKNOWN" : RegionClassifier.Classify(frame.Position);
    }

    private static string RegionOfObserver(ReconstructedTimeline timeline, int participantId, long timestamp)
    {
        var observer = GetSeries(timeline, participantId);
        var frame = observer.Frames.LastOrDefault(f => f.Timestamp <= timestamp && f.Position is not null);
        return frame?.Position is null ? "UNKNOWN" : RegionClassifier.Classify(frame.Position);
    }

    private static int AllyCountNear(ReconstructedTimeline timeline, int participantId, long timestamp)
    {
        var observer = GetSeries(timeline, participantId);
        var observerFrame = observer.Frames.LastOrDefault(f => f.Timestamp <= timestamp && f.Position is not null);
        if (observerFrame?.Position is null)
        {
            return 1;
        }

        var count = 1;
        foreach (var teammate in timeline.ParticipantFrameSeries.Where(s => s.TeamId == observer.TeamId && s.ParticipantId != participantId))
        {
            var frame = teammate.Frames.LastOrDefault(f => f.Timestamp <= timestamp && f.Position is not null);
            if (frame?.Position is not null && Geometry.Distance(observerFrame.Position, frame.Position) <= ObjectiveContestDetector.ProximityRadiusUnits)
            {
                count++;
            }
        }

        return count;
    }

    private static ParticipantFrameSeries GetSeries(ReconstructedTimeline timeline, int participantId) =>
        timeline.ParticipantFrameSeries.Single(s => s.ParticipantId == participantId);

    private static decimal Clamp(decimal value) => Math.Clamp(value, ScoreFloor, ScoreCeiling);
}
