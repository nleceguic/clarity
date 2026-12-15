using Clarity.Domain.Entities;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Prevention.Models;

/// <summary>A read-only projection of the <see cref="Pattern"/> a root-cause rule reasons about — mirrors the persisted columns, no more.</summary>
public sealed record PatternSummary
{
    public required Guid PatternId { get; init; }
    public required ErrorTaxonomyCode TaxonomyCode { get; init; }
    public required int Occurrences { get; init; }
    public required int GamesAffected { get; init; }
    public required int GamesSampled { get; init; }
    public required PatternTrend Trend { get; init; }
    public required decimal Impact { get; init; }

    /// <summary>Average confidence of the occurrences behind the pattern; null when it was computed before this was stored.</summary>
    public decimal? Confidence { get; init; }
}

/// <summary>
/// Input to <see cref="RootCauseRuleLibrary"/>/<see cref="IRootCauseEngine"/>. <see cref="EvidenceRatios"/>
/// is a named-fraction bag (e.g. <c>"WavePushProximityRatio" -&gt; 0.73</c> for the Spec §17.1 canonical
/// rule's "≥70% of flagged instances occurred within 10s of a wave-push event") — deliberately generic
/// rather than a fixed set of typed fields, because each rule needs a different piece of corroborating
/// evidence and none of that evidence (wave state, ward timing, gold-at-reset) is itself persisted
/// anywhere yet. The caller (Clarity.Worker) computes whichever ratios it can from already-available
/// data and supplies them here; a rule simply doesn't match when its required key is absent — this is
/// the same "pure engine, caller supplies pre-computed data" split every prior phase has used, applied
/// to evidence a full wave-state/vision-timing model doesn't exist to compute yet (documented as a
/// scope boundary, not silently faked).
/// </summary>
public sealed record RootCauseEvidence
{
    public required PatternSummary Pattern { get; init; }
    public required IReadOnlyDictionary<string, decimal> EvidenceRatios { get; init; }
}
