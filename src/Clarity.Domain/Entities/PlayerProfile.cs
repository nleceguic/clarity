namespace Clarity.Domain.Entities;

/// <summary>
/// The statistical performance + style profile behind Champion Advisor and Pattern grouping
/// (Spec §18.1a/b). Mutable: recalculated incrementally as new matches are analyzed (Spec §26).
/// 1—N <see cref="ChampionRecommendation"/>.
/// </summary>
public sealed class PlayerProfile
{
    public required Guid Id { get; init; }
    public required Guid PlayerId { get; init; }
    public decimal WinRate { get; set; }
    public decimal AverageKda { get; set; }
    public decimal AverageCsPerMinute { get; set; }
    public decimal AverageGoldPerMinute { get; set; }
    public decimal AverageXpPerMinute { get; set; }
    public decimal AggressionScore { get; set; }
    public decimal RiskTolerance { get; set; }
    public DateTimeOffset LastUpdatedAtUtc { get; set; }
}
