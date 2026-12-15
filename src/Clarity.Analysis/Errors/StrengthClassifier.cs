using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.Errors.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Errors;

/// <summary>
/// Spec §16 / Principle 6 mirror of <see cref="ErrorClassifier"/> — held to the identical evidence
/// and confidence rigor, not a lightweight afterthought. Same two-axis shape:
///
/// 1. DECISION-QUALITY axis (<see cref="ClassifyDecisionQualityStrengths"/>): only for decision points
///    already classified Excellent/Good, mirroring <see cref="ErrorClassifier.ClassifyDecisionQualityErrors"/>'s
///    Bad/Critical/Questionable gate exactly, with the identical primary-code-plus-overlay structure
///    (a primary per-decision-type category, plus independent overlay conditions that can each fire on
///    their own — "good map reading," "good risk management," "vision-supported play").
/// 2. WHOLE-TIMELINE axis (<see cref="ClassifyJungleClearEfficiency"/>): consistently good farming
///    efficiency has no single decision point to attach to, so — see <see cref="IStrengthClassifier"/>'s
///    doc comment — it is evaluated once per participant directly against the frame series, not once
///    per candidate. This is the strength-side counterpart to ErrorClassifier's MechanicalError axis:
///    both are independent of decision quality, evaluated on their own separate evidence.
/// </summary>
public sealed class StrengthClassifier : IStrengthClassifier
{
    public const decimal HighConfidenceInformedReadThreshold = 0.70m;
    public const decimal GoodRiskManagementScoreThreshold = 0.65m;

    public const int EfficientClearMinCampDelta = 2;
    public const long EfficientClearMaxWindowMs = 90_000;

    private static readonly IReadOnlySet<DecisionPointType> VisionSensitiveTypes = new HashSet<DecisionPointType>
    {
        DecisionPointType.Gank, DecisionPointType.Countergank, DecisionPointType.Invade,
        DecisionPointType.Counterjungle, DecisionPointType.Dive, DecisionPointType.ObjectiveContest,
    };

    private static readonly IReadOnlySet<DecisionPointType> RiskManagementSensitiveTypes = new HashSet<DecisionPointType>
    {
        DecisionPointType.Chase, DecisionPointType.ObjectiveContest,
    };

    public IReadOnlyList<ClassifiedStrength> Classify(
        ReconstructedTimeline timeline, int participantId,
        DetectedDecisionPoint candidate, DecisionScoreResult score, DecisionQuality quality) =>
        ClassifyDecisionQualityStrengths(timeline, participantId, candidate, score, quality);

    private static IReadOnlyList<ClassifiedStrength> ClassifyDecisionQualityStrengths(
        ReconstructedTimeline timeline, int participantId, DetectedDecisionPoint candidate, DecisionScoreResult score, DecisionQuality quality)
    {
        if (quality.Level is not (DecisionQualityLevel.Excellent or DecisionQualityLevel.Good))
        {
            return [];
        }

        var strengths = new List<ClassifiedStrength>
        {
            new()
            {
                Category = $"Strong{candidate.Type}",
                EvidenceEventIds = [EvidenceId.ForEvent(candidate.TimestampMs, candidate.Type.ToString())],
                Confidence = quality.Confidence,
            },
        };

        if (score.InformationConfidence.Value >= HighConfidenceInformedReadThreshold)
        {
            strengths.Add(new ClassifiedStrength
            {
                Category = "InformedMapReading",
                EvidenceEventIds = [EvidenceId.ForObservation(candidate.TimestampMs, "ENEMY_JUNGLER_POSITION")],
                Confidence = score.InformationConfidence,
            });
        }

        if (RiskManagementSensitiveTypes.Contains(candidate.Type) &&
            score.ObservableScore.Value >= GoodRiskManagementScoreThreshold &&
            score.TrueStateScore.Value >= GoodRiskManagementScoreThreshold)
        {
            strengths.Add(new ClassifiedStrength
            {
                Category = "GoodRiskManagement",
                EvidenceEventIds = [EvidenceId.ForEvent(candidate.TimestampMs, "TRUE_STATE_AGREEMENT")],
                Confidence = new Confidence(0.60m),
            });
        }

        if (VisionSensitiveTypes.Contains(candidate.Type) && HasRecentOwnWard(timeline, participantId, candidate.TimestampMs))
        {
            strengths.Add(new ClassifiedStrength
            {
                Category = "VisionSupportedPlay",
                EvidenceEventIds = [EvidenceId.ForEvent(candidate.TimestampMs, "RECENT_WARD")],
                Confidence = new Confidence(0.55m),
            });
        }

        return strengths;
    }

    /// <summary>Runs once per participant, independent of any single decision point — see the class doc comment.</summary>
    public IReadOnlyList<ClassifiedStrength> ClassifyJungleClearEfficiency(ReconstructedTimeline timeline, int participantId)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null || !string.Equals(observer.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var ordered = observer.Frames.OrderBy(f => f.Timestamp).ToList();
        var strengths = new List<ClassifiedStrength>();

        for (var i = 1; i < ordered.Count; i++)
        {
            var previous = ordered[i - 1];
            var current = ordered[i];
            var windowMs = current.Timestamp - previous.Timestamp;
            var delta = current.JungleMinionsKilled - previous.JungleMinionsKilled;

            if (windowMs is > 0 and <= EfficientClearMaxWindowMs && delta >= EfficientClearMinCampDelta)
            {
                strengths.Add(new ClassifiedStrength
                {
                    Category = "EfficientJungleClear",
                    EvidenceEventIds = [EvidenceId.ForEvent(current.Timestamp, "JUNGLE_CLEAR_RATE")],
                    Confidence = new Confidence(0.60m),
                });
            }
        }

        return strengths;
    }

    private static bool HasRecentOwnWard(ReconstructedTimeline timeline, int participantId, long timestamp) =>
        timeline.Events.OfType<WardPlacedEvent>().Any(w =>
            w.CreatorId == participantId && w.Timestamp <= timestamp && timestamp - w.Timestamp <= ErrorClassifier.VisionErrorLookbackWindowMs);
}
