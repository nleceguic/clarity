using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Patterns.Models;

/// <summary>One <see cref="Clarity.Domain.Entities.Strength"/> record, as fed into <see cref="IPatternEngine"/> by the caller that already fetched it.</summary>
public sealed record StrengthOccurrence
{
    public required string Category { get; init; }
    public required Confidence Confidence { get; init; }
    public int? ChampionId { get; init; }
    public string? GamePhase { get; init; }
}

/// <summary>All strength occurrences from one analyzed match, for one player.</summary>
public sealed record MatchStrengthSample
{
    public required Guid MatchId { get; init; }
    public required DateTimeOffset GameStartUtc { get; init; }
    public required IReadOnlyList<StrengthOccurrence> Strengths { get; init; }
}
