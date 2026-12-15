using Clarity.Domain.Knowledge;

namespace Clarity.AiCoach.Context;

/// <summary>
/// Everything the AI Coach is allowed to see for one question (Spec §19.1: "only ever given
/// already-computed Insight/Pattern/Decision objects, never raw Timeline data"). Every item below
/// carries a stable <c>Id</c> the system prompt lists explicitly and <c>ClaimVerifier</c> checks
/// citations against — nothing in this bundle is re-derived by calling into Clarity.Analysis; it is
/// all read straight from already-persisted rows via Clarity.Persistence repositories.
/// </summary>
public sealed record CoachContext
{
    public required PlayerProfileSummary? Profile { get; init; }
    public required IReadOnlyList<PatternContextItem> Patterns { get; init; }
    public required IReadOnlyList<StrengthContextItem> Strengths { get; init; }
    public required IReadOnlyList<TrainingGoalContextItem> TrainingGoals { get; init; }
    public MatchContext? Match { get; init; }

    /// <summary>Every citable id in this bundle, across all categories — the exact set <c>ClaimVerifier</c> validates cited ids against.</summary>
    public IReadOnlyList<Guid> AllCitableIds =>
    [
        .. Patterns.Select(p => p.Id),
        .. Strengths.Select(s => s.Id),
        .. TrainingGoals.Select(g => g.Id),
        .. Match?.Decisions.Select(d => d.Id) ?? [],
        .. Match?.Decisions.SelectMany(d => KnowledgeIds(d.Knowledge)) ?? [],
        .. Match?.Insights.Select(i => i.Id) ?? [],
    ];

    /// <summary>Each persisted knowledge row in a snapshot is citable by its row id; the jungler entry has none when no enemy jungler was identified.</summary>
    private static IEnumerable<Guid> KnowledgeIds(KnowledgeSnapshot? snapshot) =>
        snapshot is null
            ? []
            : snapshot.Observations.Select(o => o.Id)
                .Concat(snapshot.EnemySummonerSpells.Select(s => s.ObservationId))
                .Concat(snapshot.EnemyJungler?.ObservationId is { } junglerId ? [junglerId] : [])
                .Distinct();
}

/// <summary>Background only — aggregate stats have no single natural "id" to cite (one row per player) and are not subject to the citation-checking rule.</summary>
public sealed record PlayerProfileSummary(
    decimal WinRate, decimal AverageKda, decimal AverageCsPerMinute, decimal AverageGoldPerMinute,
    decimal AverageXpPerMinute, decimal AggressionScore, decimal RiskTolerance);

/// <summary>Spec §16/§17: a cross-match error pattern, with its root cause/prevention rule when one has been determined.</summary>
public sealed record PatternContextItem(
    Guid Id, string TaxonomyCode, int Occurrences, int GamesAffected, int GamesSampled,
    string Trend, decimal Impact, string? RootCauseDescription, string? PreventionRuleDescription, decimal? Confidence = null);

/// <summary>
/// One real, persisted <see cref="Clarity.Domain.Entities.Strength"/> record from a recent match —
/// not an aggregated "strength pattern" (Phase 11 never persisted those; see
/// <see cref="Context.CoachContextBuilder"/>'s doc comment), but genuine, individually-cited evidence.
/// </summary>
public sealed record StrengthContextItem(Guid Id, Guid MatchId, string Category, decimal Confidence);

public sealed record TrainingGoalContextItem(
    Guid Id, string Description, string TargetMetricDescription, bool IsAchieved, string? CurrentPatternTrend);

public sealed record MatchContext(
    Guid MatchId, bool Win, IReadOnlyList<DecisionContextItem> Decisions, IReadOnlyList<InsightContextItem> Insights);

/// <summary><see cref="Knowledge"/> is what the player could know at the decision's timestamp, read from persisted knowledge rows (null only when the caller built the item without it).</summary>
public sealed record DecisionContextItem(
    Guid Id, string Type, string? ActionDescription, string QualityLevel,
    IReadOnlyList<string> ErrorTaxonomyCodes, IReadOnlyList<string> StrengthCategories,
    KnowledgeSnapshot? Knowledge = null);

public sealed record InsightContextItem(Guid Id, string Summary, string Classification);
