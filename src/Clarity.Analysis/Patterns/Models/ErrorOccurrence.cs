using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Patterns.Models;

/// <summary>One <see cref="Clarity.Domain.Entities.Error"/> record, as fed into <see cref="IPatternEngine"/> by the caller that already fetched it.</summary>
public sealed record ErrorOccurrence
{
    public required ErrorTaxonomyCode TaxonomyCode { get; init; }
    public required string Severity { get; init; }
    public required Confidence Confidence { get; init; }

    /// <summary>Optional sub-dimension (Spec §16: "champion split") — supplied by the caller when known, not required.</summary>
    public int? ChampionId { get; init; }

    /// <summary>Optional sub-dimension (Spec §16: "game-phase split", e.g. "73% occur before 15:00") — a caller-classified phase label, not required.</summary>
    public string? GamePhase { get; init; }
}

/// <summary>All error occurrences from one analyzed match, for one player — the unit <see cref="IPatternEngine"/> groups across.</summary>
public sealed record MatchErrorSample
{
    public required Guid MatchId { get; init; }
    public required DateTimeOffset GameStartUtc { get; init; }
    public required IReadOnlyList<ErrorOccurrence> Errors { get; init; }
}
