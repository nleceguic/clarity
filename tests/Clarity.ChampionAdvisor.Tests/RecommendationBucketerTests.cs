using Clarity.ChampionAdvisor;
using Clarity.ChampionAdvisor.Models;
using Clarity.Domain.Entities;

namespace Clarity.ChampionAdvisor.Tests;

public sealed class RecommendationBucketerTests
{
    private static FitScoreResult Result(decimal fitScore, IReadOnlyList<FitDimensionFact>? facts = null) => new()
    {
        FitScore = fitScore,
        MetaStrengthScore = 0.5m,
        DimensionFacts = facts ?? [],
    };

    [Theory]
    [InlineData(1.00, ChampionFitBucket.BestFit)]
    [InlineData(0.75, ChampionFitBucket.BestFit)]
    [InlineData(0.74, ChampionFitBucket.Potential)]
    [InlineData(0.55, ChampionFitBucket.Potential)]
    [InlineData(0.54, ChampionFitBucket.Challenge)]
    [InlineData(0.35, ChampionFitBucket.Challenge)]
    [InlineData(0.34, ChampionFitBucket.Avoid)]
    [InlineData(0.00, ChampionFitBucket.Avoid)]
    public void Bucket_FitScore_MapsToExpectedBucketAtEveryBoundary(decimal fitScore, ChampionFitBucket expected)
    {
        Assert.Equal(expected, RecommendationBucketer.Bucket(Result(fitScore)));
    }

    [Fact]
    public void Classify_SplitsDimensionsIntoStrengthsAndImprovementsByContributionThreshold()
    {
        var facts = new List<FitDimensionFact>
        {
            new() { Dimension = "Aggression", PlayerValue = 0.9m, ChampionValue = 0.9m, FitContribution = 0.90m },
            new() { Dimension = "Scaling", PlayerValue = 0.1m, ChampionValue = 0.1m, FitContribution = 0.72m },
            new() { Dimension = "Mechanical", PlayerValue = 0.5m, ChampionValue = 0.5m, FitContribution = 0.60m }, // neither
            new() { Dimension = "Macro", PlayerValue = 0.2m, ChampionValue = 0.2m, FitContribution = 0.40m },
            new() { Dimension = "SkillshotCombo", PlayerValue = 0.1m, ChampionValue = 0.1m, FitContribution = 0.10m },
            new() { Dimension = "TeamDependency", PlayerValue = 0.5m, ChampionValue = 0.5m, FitContribution = 0.50m }, // neither (boundary)
        };

        var result = RecommendationBucketer.Classify(Result(0.60m, facts), "TestChampion");

        Assert.Equal(["Aggression", "Scaling"], result.Strengths.Select(f => f.Dimension));
        Assert.Equal(["SkillshotCombo", "Macro"], result.Improvements.Select(f => f.Dimension));
        Assert.Contains("TestChampion", result.Reason);
        Assert.Contains("potential pick", result.Reason);
        Assert.Contains("In its favor", result.Reason);
        Assert.Contains("Worth knowing", result.Reason);
    }

    [Fact]
    public void Classify_NoDimensionsQualifyAsStrengthOrImprovement_ReasonStillReportsNone()
    {
        var facts = new List<FitDimensionFact>
        {
            new() { Dimension = "Aggression", PlayerValue = 0.5m, ChampionValue = 0.5m, FitContribution = 0.60m },
        };

        var result = RecommendationBucketer.Classify(Result(0.60m, facts), "Neutral Champion");

        Assert.Empty(result.Strengths);
        Assert.Empty(result.Improvements);
        Assert.Contains("No dimension stands out", result.Reason);
        Assert.DoesNotContain("Worth knowing", result.Reason);
    }
}
