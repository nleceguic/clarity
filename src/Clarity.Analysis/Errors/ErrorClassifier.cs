using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.Errors.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Errors;

/// <summary>
/// Spec §15 deterministic post-processor over Decision Engine output. Two independent axes, per the
/// spec's own explicit instruction that "mechanical vs. decision vs. information vs. execution error
/// are kept as separate first-class taxonomically-tagged dimensions, not folded together":
///
/// 1. DECISION-QUALITY axis (<see cref="ClassifyDecisionQualityErrors"/>): only for decision points the
///    Decision Engine already classified Bad/Critical/Questionable (Spec §15 acceptance: "for every
///    DecisionPoint classified Bad, Critical, or Questionable"). A primary taxonomy code comes from a
///    documented decision-type mapping; zero or more overlay codes (<see cref="ErrorTaxonomyCode.InformationError"/>,
///    <see cref="ErrorTaxonomyCode.VisionError"/>, <see cref="ErrorTaxonomyCode.OverforceGreed"/>,
///    <see cref="ErrorTaxonomyCode.PathingError"/>) are added when their own independent evidence
///    condition holds — this is the mechanism that produces genuinely compound errors.
/// 2. EXECUTION axis (<see cref="ClassifyMechanicalErrors"/>): <see cref="ErrorTaxonomyCode.MechanicalError"/>
///    is evaluated for EVERY decision point regardless of quality — a well-decided engage (high
///    observable score, i.e. Excellent/Good/Neutral) followed shortly by the observer's own death is
///    evidence of an execution failure, not a decision failure, and must never be folded into a
///    decision-quality error on the engage itself.
///
/// Data-availability note: Timeline-V5 has no discrete "skillshot missed" event (confirmed absent from
/// the modeled event taxonomy since Phase 4/7 — the same category of gap as Phase 8's "no summoner-
/// spell-cast event" finding). "The observer died shortly after an otherwise-sound engage" is the
/// closest honest, deterministic proxy Timeline data can support for execution failure; it is
/// documented here explicitly rather than silently presented as a literal skillshot detector.
/// </summary>
public sealed class ErrorClassifier : IErrorClassifier
{
    /// <summary>A decision this good that still ends in the observer's own death shortly after is evidence of execution failure, not a bad plan — see the class doc comment.</summary>
    public const decimal MechanicalErrorObservableThreshold = 0.65m;
    public const long MechanicalErrorDeathWindowMs = 15_000;

    public const decimal LowConfidenceInformationErrorThreshold = 0.60m;
    public const long VisionErrorLookbackWindowMs = 60_000;
    public const decimal OverforceGreedTrueStateDeltaThreshold = 0.20m;
    public const int PathingErrorGoldThreshold = 1000;

    private static readonly IReadOnlyDictionary<DecisionPointType, ErrorTaxonomyCode> PrimaryCodeByType = new Dictionary<DecisionPointType, ErrorTaxonomyCode>
    {
        [DecisionPointType.Gank] = ErrorTaxonomyCode.GankError,
        [DecisionPointType.Countergank] = ErrorTaxonomyCode.GankError,
        [DecisionPointType.Invade] = ErrorTaxonomyCode.GankError,
        [DecisionPointType.Counterjungle] = ErrorTaxonomyCode.GankError,
        [DecisionPointType.ObjectiveContest] = ErrorTaxonomyCode.ObjectiveError,
        [DecisionPointType.Recall] = ErrorTaxonomyCode.ResetError,
        [DecisionPointType.Reset] = ErrorTaxonomyCode.ResetError,
        [DecisionPointType.Dive] = ErrorTaxonomyCode.PositioningError,
        [DecisionPointType.Chase] = ErrorTaxonomyCode.Chase,
        [DecisionPointType.RotationPathing] = ErrorTaxonomyCode.ResourceAllocationError,
        [DecisionPointType.TempoDecision] = ErrorTaxonomyCode.TempoError,
        [DecisionPointType.ConversionOfAdvantage] = ErrorTaxonomyCode.AdvantageConversionError,
    };

    private static readonly IReadOnlySet<DecisionPointType> VisionSensitiveTypes = new HashSet<DecisionPointType>
    {
        DecisionPointType.Gank, DecisionPointType.Countergank, DecisionPointType.Invade,
        DecisionPointType.Counterjungle, DecisionPointType.Dive, DecisionPointType.ObjectiveContest,
    };

    private static readonly IReadOnlySet<DecisionPointType> OverforceSensitiveTypes = new HashSet<DecisionPointType>
    {
        DecisionPointType.Chase, DecisionPointType.ObjectiveContest,
    };

    public IReadOnlyList<ClassifiedError> Classify(
        ReconstructedTimeline timeline, int participantId,
        DetectedDecisionPoint candidate, DecisionScoreResult score, DecisionQuality quality)
    {
        var errors = new List<ClassifiedError>();
        errors.AddRange(ClassifyDecisionQualityErrors(timeline, participantId, candidate, score, quality));
        errors.AddRange(ClassifyMechanicalErrors(timeline, participantId, candidate, score));
        return errors;
    }

    private static IReadOnlyList<ClassifiedError> ClassifyDecisionQualityErrors(
        ReconstructedTimeline timeline, int participantId, DetectedDecisionPoint candidate, DecisionScoreResult score, DecisionQuality quality)
    {
        if (quality.Level is not (DecisionQualityLevel.Bad or DecisionQualityLevel.Critical or DecisionQualityLevel.Questionable))
        {
            return [];
        }

        var errors = new List<ClassifiedError>
        {
            new()
            {
                TaxonomyCode = PrimaryCodeByType[candidate.Type],
                Severity = SeverityFor(quality.Level),
                EvidenceEventIds = [EvidenceId.ForEvent(candidate.TimestampMs, candidate.Type.ToString())],
                ProbableCause = $"{candidate.Type} classified {quality.Level} (observable score {score.ObservableScore.Value:0.00}).",
                Confidence = quality.Confidence,
            },
        };

        if (score.InformationConfidence.Value < LowConfidenceInformationErrorThreshold)
        {
            errors.Add(new ClassifiedError
            {
                TaxonomyCode = ErrorTaxonomyCode.InformationError,
                Severity = SeverityFor(quality.Level),
                EvidenceEventIds = [EvidenceId.ForObservation(candidate.TimestampMs, "ENEMY_JUNGLER_POSITION")],
                ProbableCause = $"Decision scored under low information confidence ({score.InformationConfidence.Value:0.00}) — the available knowledge state did not support a confident read.",
                Confidence = new Confidence(1m - score.InformationConfidence.Value),
            });
        }

        if (VisionSensitiveTypes.Contains(candidate.Type) && !HasRecentOwnWard(timeline, participantId, candidate.TimestampMs))
        {
            errors.Add(new ClassifiedError
            {
                TaxonomyCode = ErrorTaxonomyCode.VisionError,
                Severity = SeverityFor(quality.Level),
                EvidenceEventIds = [EvidenceId.ForEvent(candidate.TimestampMs, "NO_RECENT_WARD")],
                ProbableCause = $"No ward placed by the observer in the {VisionErrorLookbackWindowMs / 1000}s before this decision.",
                Confidence = new Confidence(0.55m),
            });
        }

        if (OverforceSensitiveTypes.Contains(candidate.Type) &&
            score.ObservableScore.Value - score.TrueStateScore.Value >= OverforceGreedTrueStateDeltaThreshold)
        {
            errors.Add(new ClassifiedError
            {
                TaxonomyCode = ErrorTaxonomyCode.OverforceGreed,
                Severity = SeverityFor(quality.Level),
                EvidenceEventIds = [EvidenceId.ForEvent(candidate.TimestampMs, "TRUE_STATE_DELTA")],
                ProbableCause = $"True-state score ({score.TrueStateScore.Value:0.00}) was substantially worse than the observable read ({score.ObservableScore.Value:0.00}) — the real situation did not justify continuing.",
                Confidence = new Confidence(0.60m),
            });
        }

        if (candidate.Type == DecisionPointType.Reset && HasLowGold(timeline, participantId, candidate.TimestampMs))
        {
            errors.Add(new ClassifiedError
            {
                TaxonomyCode = ErrorTaxonomyCode.PathingError,
                Severity = SeverityFor(quality.Level),
                EvidenceEventIds = [EvidenceId.ForEvent(candidate.TimestampMs, "LOW_GOLD_RESET")],
                ProbableCause = $"Reset with under {PathingErrorGoldThreshold}g banked — the clear route did not generate enough value to justify the trip's tempo cost.",
                Confidence = new Confidence(0.55m),
            });
        }

        return errors;
    }

    /// <summary>
    /// Runs for EVERY decision point, independent of its quality classification — see the class doc
    /// comment. Never contributes to, or is gated by, the decision-quality axis above.
    /// </summary>
    private static IReadOnlyList<ClassifiedError> ClassifyMechanicalErrors(
        ReconstructedTimeline timeline, int participantId, DetectedDecisionPoint candidate, DecisionScoreResult score)
    {
        if (score.ObservableScore.Value < MechanicalErrorObservableThreshold)
        {
            return [];
        }

        var observerDied = timeline.Events.OfType<ChampionKillEvent>().Any(k =>
            k.VictimId == participantId &&
            k.Timestamp >= candidate.TimestampMs &&
            k.Timestamp - candidate.TimestampMs <= MechanicalErrorDeathWindowMs);

        if (!observerDied)
        {
            return [];
        }

        return
        [
            new ClassifiedError
            {
                TaxonomyCode = ErrorTaxonomyCode.MechanicalError,
                Severity = "Medium",
                EvidenceEventIds = [EvidenceId.ForEvent(candidate.TimestampMs, "OBSERVER_DEATH_AFTER_SOUND_DECISION")],
                ProbableCause = $"The {candidate.Type} decision itself was sound (observable score {score.ObservableScore.Value:0.00}), but the observer died within {MechanicalErrorDeathWindowMs / 1000}s of it — an execution failure, not a decision failure.",
                Confidence = new Confidence(0.50m),
            },
        ];
    }

    private static string SeverityFor(DecisionQualityLevel level) => level switch
    {
        DecisionQualityLevel.Critical => "High",
        DecisionQualityLevel.Bad => "Medium",
        _ => "Low",
    };

    private static bool HasRecentOwnWard(ReconstructedTimeline timeline, int participantId, long timestamp) =>
        timeline.Events.OfType<WardPlacedEvent>().Any(w =>
            w.CreatorId == participantId && w.Timestamp <= timestamp && timestamp - w.Timestamp <= VisionErrorLookbackWindowMs);

    private static bool HasLowGold(ReconstructedTimeline timeline, int participantId, long timestamp)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        var frame = observer?.Frames.LastOrDefault(f => f.Timestamp <= timestamp && f.Position is not null);
        return (frame?.CurrentGold ?? 0) < PathingErrorGoldThreshold;
    }
}
