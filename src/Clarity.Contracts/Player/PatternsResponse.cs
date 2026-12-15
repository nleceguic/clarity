using Clarity.Contracts.Training;

namespace Clarity.Contracts.Player;

/// <summary>GET /api/v1/player/patterns — Spec §16 error patterns, each with its Spec §17 root cause/prevention rule when one has been computed.</summary>
public sealed record PatternsResponse(
    bool IsAvailable,
    string? UnavailableReason,
    int? GamesSampled,
    int? MinimumRequired,
    IReadOnlyList<PatternResponse>? Patterns);

public sealed record PatternResponse(
    Guid Id,
    string TaxonomyCode,
    int Occurrences,
    int GamesAffected,
    int GamesSampled,
    string Trend,
    decimal Impact,
    decimal? Confidence, // average confidence of the pattern's occurrences; null until the pattern is recomputed
    RootCauseResponse? RootCause,
    PreventionRuleResponse? PreventionRule);

public sealed record RootCauseResponse(string CauseDescription, string Classification, decimal Confidence);
