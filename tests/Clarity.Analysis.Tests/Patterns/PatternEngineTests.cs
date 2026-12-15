using Clarity.Analysis.Patterns;
using Clarity.Analysis.Patterns.Models;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Patterns.PatternTestFixtures;

namespace Clarity.Analysis.Tests.Patterns;

public sealed class PatternEngineTests
{
    private readonly PatternEngine _engine = new();
    private static readonly DateTimeOffset Day0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void LinearRegressionSlope_FlatData_IsZero()
    {
        var slope = PatternEngine.LinearRegressionSlope([1, 1, 1, 1, 1]);

        Assert.Equal(0m, slope);
    }

    [Fact]
    public void LinearRegressionSlope_MonotonicallyIncreasingData_IsPositive()
    {
        var slope = PatternEngine.LinearRegressionSlope([0, 0, 1, 1, 2, 2]);

        Assert.True(slope > 0m, $"expected a positive slope, got {slope}");
    }

    [Fact]
    public void LinearRegressionSlope_MonotonicallyDecreasingData_IsNegative()
    {
        var slope = PatternEngine.LinearRegressionSlope([2, 2, 1, 1, 0, 0]);

        Assert.True(slope < 0m, $"expected a negative slope, got {slope}");
    }

    [Fact]
    public void LinearRegressionSlope_SingleMatch_IsZero()
    {
        var slope = PatternEngine.LinearRegressionSlope([3]);

        Assert.Equal(0m, slope);
    }

    [Theory]
    [InlineData(0.12, PatternTrend.Increasing)]
    [InlineData(0.03, PatternTrend.Increasing)]
    [InlineData(0.02, PatternTrend.Stable)]
    [InlineData(0.00, PatternTrend.Stable)]
    [InlineData(-0.02, PatternTrend.Stable)]
    [InlineData(-0.03, PatternTrend.Decreasing)]
    [InlineData(-0.12, PatternTrend.Decreasing)]
    public void ClassifyTrend_MapsSlopeToDocumentedBands(double slope, PatternTrend expected)
    {
        Assert.Equal(expected, PatternEngine.ClassifyTrend((decimal)slope));
    }

    [Theory]
    [InlineData(0.90, "High")]
    [InlineData(0.65, "High")]
    [InlineData(0.64, "Medium")]
    [InlineData(0.40, "Medium")]
    [InlineData(0.39, "Low")]
    [InlineData(0.00, "Low")]
    public void ImpactLabel_MapsScoreToDocumentedBands(double impact, string expected)
    {
        Assert.Equal(expected, PatternEngine.ImpactLabel((decimal)impact));
    }

    [Fact]
    public void ComputeErrorPatterns_FewerThanMinimumSample_ReturnsInsufficientDataResult()
    {
        var matches = Enumerable.Range(0, 5).Select(i => EmptyMatch(Day0.AddDays(i))).ToList();

        var result = _engine.ComputeErrorPatterns(matches, minimumSample: 10);

        var insufficient = Assert.IsType<InsufficientDataResult>(result);
        Assert.Equal(5, insufficient.GamesSampled);
        Assert.Equal(10, insufficient.MinimumRequired);
    }

    [Fact]
    public void ComputeErrorPatterns_ExactlyMinimumSample_ComputesPatternList()
    {
        var matches = Enumerable.Range(0, 10)
            .Select(i => Match(Day0.AddDays(i), (ErrorTaxonomyCode.GankError, "Medium", 0.70m)))
            .ToList();

        var result = _engine.ComputeErrorPatterns(matches, minimumSample: 10);

        Assert.IsType<PatternListResult>(result);
    }

    [Fact]
    public void ComputeErrorPatterns_MultipleTaxonomyCodes_GroupsEachIndependently()
    {
        var matches = new List<MatchErrorSample>();
        for (var i = 0; i < 10; i++)
        {
            matches.Add(i < 5
                ? Match(Day0.AddDays(i), (ErrorTaxonomyCode.GankError, "Medium", 0.70m))
                : Match(Day0.AddDays(i), (ErrorTaxonomyCode.VisionError, "Low", 0.60m)));
        }

        var result = (PatternListResult)_engine.ComputeErrorPatterns(matches, minimumSample: 10);

        var gank = result.Patterns.Single(p => p.Code == nameof(ErrorTaxonomyCode.GankError));
        var vision = result.Patterns.Single(p => p.Code == nameof(ErrorTaxonomyCode.VisionError));
        Assert.Equal(5, gank.Occurrences);
        Assert.Equal(5, gank.GamesAffected);
        Assert.Equal(5, vision.Occurrences);
        Assert.Equal(5, vision.GamesAffected);
    }

    [Fact]
    public void ComputeErrorPatterns_MultipleOccurrencesInOneMatch_CountsAllOfThem()
    {
        var matches = Enumerable.Range(0, 10)
            .Select(i => i == 0
                ? Match(Day0.AddDays(i), (ErrorTaxonomyCode.GankError, "Medium", 0.7m), (ErrorTaxonomyCode.GankError, "Medium", 0.7m))
                : EmptyMatch(Day0.AddDays(i)))
            .ToList();

        var result = (PatternListResult)_engine.ComputeErrorPatterns(matches, minimumSample: 10);

        var gank = Assert.Single(result.Patterns);
        Assert.Equal(2, gank.Occurrences);
        Assert.Equal(1, gank.GamesAffected); // both occurrences are in the same match
    }

    /// <summary>
    /// An inferred gank (detection confidence 0.55) costs as much as one anchored by a kill: impact must
    /// not shrink with confidence, or the same mistake would weigh less depending on how it ended.
    /// </summary>
    [Fact]
    public void ComputeErrorPatterns_SameSeverityAtDifferentConfidence_HasTheSameImpact()
    {
        var anchored = (PatternListResult)_engine.ComputeErrorPatterns(
            Enumerable.Range(0, 10).Select(i => Match(Day0.AddDays(i), (ErrorTaxonomyCode.GankError, "High", 0.95m))).ToList());
        var inferred = (PatternListResult)_engine.ComputeErrorPatterns(
            Enumerable.Range(0, 10).Select(i => Match(Day0.AddDays(i), (ErrorTaxonomyCode.GankError, "High", 0.30m))).ToList());

        Assert.Equal(anchored.Patterns[0].Impact, inferred.Patterns[0].Impact);
        Assert.Equal(1.000m, inferred.Patterns[0].Impact);
        Assert.Equal(0.95m, anchored.Patterns[0].Confidence);
        Assert.Equal(0.30m, inferred.Patterns[0].Confidence);
    }

    [Fact]
    public void ComputeErrorPatterns_Impact_IsTheAverageSeverityWeight_AndConfidenceTheAverageConfidence()
    {
        var matches = Enumerable.Range(0, 10)
            .Select(i => Match(Day0.AddDays(i), (ErrorTaxonomyCode.GankError, i < 5 ? "High" : "Low", i < 5 ? 0.80m : 0.40m)))
            .ToList();

        var gank = Assert.Single(((PatternListResult)_engine.ComputeErrorPatterns(matches)).Patterns);

        Assert.Equal(Math.Round((PatternEngine.HighSeverityWeight + PatternEngine.LowSeverityWeight) / 2, 3), gank.Impact);
        Assert.Equal(0.600m, gank.Confidence);
    }

    [Fact]
    public void ComputeErrorPatterns_CalledTwiceOnSameData_ProducesIdenticalOutput()
    {
        var matches = BuildWorkedExampleMatches();

        var first = (PatternListResult)_engine.ComputeErrorPatterns(matches, minimumSample: 10);
        var second = (PatternListResult)_engine.ComputeErrorPatterns(matches, minimumSample: 10);

        Assert.Equal(first.Patterns, second.Patterns);
    }

    /// <summary>
    /// Spec §16 worked-example reproduction — the acceptance bar for this phase: "Low-value ganks:
    /// 19 occurrences, 14/20 games affected, 0.95 average, Increasing trend, High impact." Synthetic
    /// data: 20 matches, GankError occurs in 14 of them (6 empty), totalling 19 occurrences (9 matches
    /// with 1 occurrence, 5 matches with 2), chronologically weighted toward the second half of the
    /// window to produce a genuine increasing trend, each occurrence carrying High severity at 0.75
    /// confidence to land the impact score in the High band.
    /// </summary>
    [Fact]
    public void ComputeErrorPatterns_Spec16WorkedExample_ReproducesExactPublishedNumbers()
    {
        var matches = BuildWorkedExampleMatches();

        var result = (PatternListResult)_engine.ComputeErrorPatterns(matches, minimumSample: 10);

        var lowValueGanks = Assert.Single(result.Patterns);
        Assert.Equal(nameof(ErrorTaxonomyCode.GankError), lowValueGanks.Code);
        Assert.Equal(19, lowValueGanks.Occurrences);
        Assert.Equal(14, lowValueGanks.GamesAffected);
        Assert.Equal(20, lowValueGanks.GamesSampled);
        Assert.Equal(0.95m, lowValueGanks.AveragePerGame);
        Assert.Equal(PatternTrend.Increasing, lowValueGanks.Trend);
        Assert.Equal("High", lowValueGanks.ImpactLabel);
    }

    private static List<MatchErrorSample> BuildWorkedExampleMatches()
    {
        // 6 matches with 0 occurrences, then 9 matches with 1, then 5 matches with 2 — chronological
        // order, so occurrences concentrate later in the window (a real Increasing trend), summing to
        // 6*0 + 9*1 + 5*2 = 19 occurrences across 14 non-empty (games-affected) of 20 sampled matches.
        var counts = new List<int>();
        counts.AddRange(Enumerable.Repeat(0, 6));
        counts.AddRange(Enumerable.Repeat(1, 9));
        counts.AddRange(Enumerable.Repeat(2, 5));

        return counts.Select((count, i) =>
        {
            var errors = Enumerable.Range(0, count)
                .Select(_ => (ErrorTaxonomyCode.GankError, "High", 0.75m))
                .ToArray();
            return Match(Day0.AddDays(i), errors);
        }).ToList();
    }
}
