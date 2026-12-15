using Clarity.Domain.Entities;

namespace Clarity.Analysis.Patterns.Models;

/// <summary>
/// Spec §16's per-taxonomy-code (or per-strength-category) aggregate — mirrors
/// <see cref="Clarity.Domain.Entities.Pattern"/>'s persisted columns exactly (<see cref="Occurrences"/>,
/// <see cref="GamesAffected"/>, <see cref="GamesSampled"/>, <see cref="Trend"/>, <see cref="Impact"/>),
/// plus <see cref="Slope"/>/<see cref="ImpactLabel"/> (the raw/labelled forms behind Trend/Impact,
/// useful for review and testing) and optional champion/game-phase breakdowns (Spec §16's worked
/// example: "Champion split... Game-phase split...") that have no column on the Pattern table today
/// and are therefore not persisted this phase — available on this richer in-memory result for a
/// future API surface, the same "computed but not yet persisted" resolution Phase 9a used for
/// risk/reward breakdowns.
/// </summary>
public sealed record ComputedPattern
{
    public required string Code { get; init; }
    public required int Occurrences { get; init; }
    public required int GamesAffected { get; init; }
    public required int GamesSampled { get; init; }
    public required decimal AveragePerGame { get; init; }
    public required decimal Slope { get; init; }
    public required PatternTrend Trend { get; init; }
    public required decimal Impact { get; init; }
    public required string ImpactLabel { get; init; }

    /// <summary>Average confidence of the occurrences behind this pattern, reported next to <see cref="Impact"/>.</summary>
    public required decimal Confidence { get; init; }
    public IReadOnlyDictionary<int, int>? ChampionBreakdown { get; init; }
    public IReadOnlyDictionary<string, decimal>? GamePhaseBreakdownPercent { get; init; }
}

/// <summary>Discriminated result of a pattern computation — Spec §16's explicit "don't compute on too little evidence" gate.</summary>
public abstract record PatternComputationResult;

public sealed record PatternListResult(IReadOnlyList<ComputedPattern> Patterns) : PatternComputationResult;

/// <summary>Returned instead of a <see cref="PatternListResult"/> when <see cref="GamesSampled"/> is below the caller's <c>minimumSample</c> — never silently computed on too little evidence.</summary>
public sealed record InsufficientDataResult(int GamesSampled, int MinimumRequired) : PatternComputationResult;
