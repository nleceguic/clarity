using Clarity.Domain.Enums;

namespace Clarity.Domain.Entities;

/// <summary>Per Spec §16: the direction of a pattern's trend across the sampled match window.</summary>
public enum PatternTrend
{
    Increasing,
    Stable,
    Decreasing
}

/// <summary>
/// A recurring cross-match grouping of <see cref="Error"/> or <see cref="Strength"/> records
/// (Spec §16). Unlike per-match analytical records, a Pattern's aggregates are updated
/// incrementally as new matches are analyzed (Spec §26) rather than replaced wholesale, so it
/// is modeled as mutable. 0—1 <see cref="RootCause"/>; 0—1 <see cref="PreventionRule"/>.
/// </summary>
public sealed class Pattern
{
    public required Guid Id { get; init; }
    public required Guid PlayerProfileId { get; init; }
    public required ErrorTaxonomyCode TaxonomyCode { get; init; }
    public int Occurrences { get; set; }
    public int GamesAffected { get; set; }
    public int GamesSampled { get; set; }
    public PatternTrend Trend { get; set; }

    /// <summary>Numeric impact score per REQ-PATTERN-001's acceptance criteria.</summary>
    public decimal Impact { get; set; }

    /// <summary>Average confidence of the occurrences behind the pattern. Null for rows computed before it was stored.</summary>
    public decimal? Confidence { get; set; }

    public Guid? RootCauseId { get; set; }
    public Guid? PreventionRuleId { get; set; }
}
