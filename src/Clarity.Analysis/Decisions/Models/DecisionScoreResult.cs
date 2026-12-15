using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Decisions.Models;

/// <summary>
/// Output of <see cref="Decisions.IDecisionScorer"/> — the three-level evaluation Spec §14.2/REQ-DEC-002
/// requires: <see cref="ObservableScore"/> (knowledge-filtered), <see cref="TrueStateScore"/> (full
/// ground truth), and at least one <see cref="Alternatives"/> entry, every one of them carrying its
/// own <see cref="Confidence"/> value (Principle 3 — never a bare probability).
/// <see cref="InformationConfidence"/> is the meta-confidence in the evaluation's inputs (lower when the
/// observable score rested on genuinely unknown information). <see cref="Confidence"/> is the value shown
/// with the scores: <see cref="InformationConfidence"/> times the detector's
/// <see cref="DetectedDecisionPoint.DetectionConfidence"/>, so a decision inferred from positions alone
/// carries less confidence without its scores changing.
/// </summary>
public sealed record DecisionScoreResult
{
    public required Confidence ObservableScore { get; init; }
    public required Confidence TrueStateScore { get; init; }
    public required Confidence Confidence { get; init; }
    public required Confidence InformationConfidence { get; init; }
    public required RiskRewardBreakdown RiskReward { get; init; }
    public required IReadOnlyList<ScoredAlternative> Alternatives { get; init; }
}
