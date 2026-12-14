namespace Clarity.Contracts.Matches;

/// <summary>
/// GET /api/v1/matches/{id}/decisions — one decision point (Spec §14) with its full scored/classified
/// aggregate. <see cref="ObservableScore"/>/<see cref="TrueStateScore"/> both pair with a Confidence
/// property per the "never a bare probability" rule; this MVP schema tracks one overall classification
/// confidence per decision point (<c>DecisionPoint.Confidence</c>), so both pairs currently carry the
/// same underlying value — documented rather than fabricating two independent numbers.
/// <see cref="KnowledgeSnapshot"/> is always present; see <see cref="KnowledgeSnapshotResponse.IsAvailable"/>.
/// </summary>
public sealed record DecisionPointResponse(
    Guid Id,
    long TimestampMs,
    string Type,
    decimal ObservableScore,
    decimal ObservableScoreConfidence,
    decimal TrueStateScore,
    decimal TrueStateScoreConfidence,
    string QualityLevel,
    decimal QualityConfidence,
    ActionResponse? Action,
    IReadOnlyList<AlternativeResponse> Alternatives,
    IReadOnlyList<DecisionErrorResponse> Errors,
    IReadOnlyList<DecisionStrengthResponse> Strengths,
    KnowledgeSnapshotResponse KnowledgeSnapshot);

public sealed record ActionResponse(string Description, long TimestampMs);

/// <summary>
/// <see cref="CounterfactualValue"/> is a scored counterfactual outcome estimate, not itself named
/// "...Score"/"...Probability" — deliberately, since a per-value confidence pairing would just
/// duplicate the same real <see cref="Confidence"/> field under a different name.
/// </summary>
public sealed record AlternativeResponse(string Description, decimal CounterfactualValue, decimal Confidence);

public sealed record DecisionErrorResponse(string TaxonomyCode, string Severity, string? ProbableCause, decimal Confidence);

public sealed record DecisionStrengthResponse(string Category, decimal Confidence);
