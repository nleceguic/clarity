using Clarity.Analysis.Patterns.Models;
using Clarity.Domain.Entities;

namespace Clarity.Analysis.Patterns;

/// <summary>
/// Spec §16 deterministic post-processor over already-persisted Error/Strength records — pure
/// statistics, zero AI/LLM involvement (Principle 4, Spec §16's explicit statement). Runs after N
/// matches are analyzed (default <see cref="DefaultMinimumSample"/> = 10, matching Spec §16's "default
/// 10").
///
/// Trend classification: a hand-rolled simple linear regression slope (no statistics library — this
/// is intentionally small math, per this phase's constraints) over the per-match occurrence counts in
/// chronological order (x = 0..N-1 match index, y = occurrence count that match). The slope is in
/// "occurrences per match, per match-index step." <see cref="TrendSlopeThreshold"/> = 0.03 is the
/// classification boundary: occurrence counts are small non-negative integers, so a slope below ~0.03
/// implies less than roughly a 0.5–0.6 occurrence drift across a typical 10–20 game sampling window —
/// not distinguishable from integer-rounding noise at that granularity. A slope at or above the
/// threshold (either sign) is a real, visible drift over the window and is classified Increasing/
/// Decreasing; anything smaller is Stable.
///
/// Impact: the average severity weight across every occurrence of that taxonomy code: how much the
/// pattern costs when it happens. Confidence is not folded into it: an error the detector inferred
/// (e.g. a gank without a kill, detection confidence 0.55) costs as much as one anchored by a kill, so
/// weighting impact by confidence would make the same mistake look smaller depending on how it ended.
/// Confidence is reported next to it instead, as the average confidence of those occurrences.
/// <see cref="HighImpactThreshold"/>/<see cref="MediumImpactThreshold"/>
/// convert the resulting [0,1] score into the spec's own qualitative Low/Medium/High label (Spec §16's
/// worked example presents impact as a label, "Impact: High" — Phase 1 modeled
/// <see cref="Pattern.Impact"/> as the underlying numeric score instead of that literal string column,
/// so this label is a computed convenience over that number, not a second persisted value).
/// </summary>
public sealed class PatternEngine : IPatternEngine
{
    public const int DefaultMinimumSample = 10;

    public const decimal TrendSlopeThreshold = 0.03m;

    public const decimal HighImpactThreshold = 0.65m;
    public const decimal MediumImpactThreshold = 0.40m;

    public const decimal HighSeverityWeight = 1.00m;
    public const decimal MediumSeverityWeight = 0.66m;
    public const decimal LowSeverityWeight = 0.33m;
    public const decimal UnknownSeverityWeight = 0.50m;

    public PatternComputationResult ComputeErrorPatterns(IReadOnlyList<MatchErrorSample> matches, int minimumSample = DefaultMinimumSample)
    {
        if (matches.Count < minimumSample)
        {
            return new InsufficientDataResult(matches.Count, minimumSample);
        }

        var ordered = matches.OrderBy(m => m.GameStartUtc).ToList();
        var codes = ordered.SelectMany(m => m.Errors.Select(e => e.TaxonomyCode)).Distinct();

        var patterns = codes.Select(code =>
        {
            var perMatchOccurrences = ordered.Select(m => m.Errors.Where(e => e.TaxonomyCode == code).ToList()).ToList();
            var all = perMatchOccurrences.SelectMany(o => o).ToList();

            return BuildPattern(
                code.ToString(), perMatchOccurrences.Select(o => o.Count).ToList(),
                all.Select(o => SeverityWeight(o.Severity)).ToList(), all.Select(o => o.Confidence.Value).ToList(),
                all.Select(o => o.ChampionId).ToList(), all.Select(o => o.GamePhase).ToList());
        }).ToList();

        return new PatternListResult(patterns.OrderByDescending(p => p.Occurrences).ToList());
    }

    public PatternComputationResult ComputeStrengthPatterns(IReadOnlyList<MatchStrengthSample> matches, int minimumSample = DefaultMinimumSample)
    {
        if (matches.Count < minimumSample)
        {
            return new InsufficientDataResult(matches.Count, minimumSample);
        }

        var ordered = matches.OrderBy(m => m.GameStartUtc).ToList();
        var categories = ordered.SelectMany(m => m.Strengths.Select(s => s.Category)).Distinct();

        var patterns = categories.Select(category =>
        {
            var perMatchOccurrences = ordered.Select(m => m.Strengths.Where(s => s.Category == category).ToList()).ToList();
            var all = perMatchOccurrences.SelectMany(o => o).ToList();

            // Strengths carry no severity, so there is no cost axis to average: their impact stays the
            // average confidence, as it was before errors stopped folding confidence into impact.
            var confidences = all.Select(o => o.Confidence.Value).ToList();
            return BuildPattern(
                category, perMatchOccurrences.Select(o => o.Count).ToList(), confidences, confidences,
                all.Select(o => o.ChampionId).ToList(), all.Select(o => o.GamePhase).ToList());
        }).ToList();

        return new PatternListResult(patterns.OrderByDescending(p => p.Occurrences).ToList());
    }

    private static ComputedPattern BuildPattern(
        string code, IReadOnlyList<int> perMatchCounts, IReadOnlyList<decimal> impactWeights, IReadOnlyList<decimal> confidences,
        IReadOnlyList<int?> championIds, IReadOnlyList<string?> gamePhases)
    {
        var occurrences = perMatchCounts.Sum();
        var gamesAffected = perMatchCounts.Count(c => c > 0);
        var gamesSampled = perMatchCounts.Count;
        var averagePerGame = gamesSampled == 0 ? 0m : Math.Round((decimal)occurrences / gamesSampled, 3);

        var slope = LinearRegressionSlope(perMatchCounts);
        var trend = ClassifyTrend(slope);

        var impact = impactWeights.Count == 0 ? 0m : Math.Round(impactWeights.Average(), 3);
        var confidence = confidences.Count == 0 ? 0m : Math.Round(confidences.Average(), 3);
        var impactLabel = ImpactLabel(impact);

        var championBreakdown = championIds.Any(c => c is not null)
            ? championIds.Where(c => c is not null).GroupBy(c => c!.Value).ToDictionary(g => g.Key, g => g.Count())
            : null;

        var gamePhaseBreakdown = gamePhases.Any(p => p is not null)
            ? gamePhases.Where(p => p is not null)
                .GroupBy(p => p!)
                .ToDictionary(g => g.Key, g => Math.Round(100m * g.Count() / occurrences, 1))
            : null;

        return new ComputedPattern
        {
            Code = code,
            Occurrences = occurrences,
            GamesAffected = gamesAffected,
            GamesSampled = gamesSampled,
            AveragePerGame = averagePerGame,
            Slope = slope,
            Trend = trend,
            Impact = impact,
            Confidence = confidence,
            ImpactLabel = impactLabel,
            ChampionBreakdown = championBreakdown,
            GamePhaseBreakdownPercent = gamePhaseBreakdown,
        };
    }

    /// <summary>Ordinary least-squares slope of y (per-match occurrence count) against x (0-based chronological match index) — hand-rolled per this phase's "no statistics library" constraint.</summary>
    public static decimal LinearRegressionSlope(IReadOnlyList<int> occurrencesByMatch)
    {
        var n = occurrencesByMatch.Count;
        if (n < 2)
        {
            return 0m;
        }

        double sumX = 0, sumY = 0, sumXY = 0, sumX2 = 0;
        for (var i = 0; i < n; i++)
        {
            sumX += i;
            sumY += occurrencesByMatch[i];
            sumXY += i * (double)occurrencesByMatch[i];
            sumX2 += (double)i * i;
        }

        var denominator = (n * sumX2) - (sumX * sumX);
        if (denominator == 0)
        {
            return 0m;
        }

        var slope = ((n * sumXY) - (sumX * sumY)) / denominator;
        return (decimal)slope;
    }

    public static PatternTrend ClassifyTrend(decimal slope) => slope switch
    {
        _ when slope >= TrendSlopeThreshold => PatternTrend.Increasing,
        _ when slope <= -TrendSlopeThreshold => PatternTrend.Decreasing,
        _ => PatternTrend.Stable,
    };

    public static string ImpactLabel(decimal impact) => impact switch
    {
        _ when impact >= HighImpactThreshold => "High",
        _ when impact >= MediumImpactThreshold => "Medium",
        _ => "Low",
    };

    private static decimal SeverityWeight(string severity) => severity switch
    {
        "High" => HighSeverityWeight,
        "Medium" => MediumSeverityWeight,
        "Low" => LowSeverityWeight,
        _ => UnknownSeverityWeight,
    };
}
