using Clarity.Analysis.Prevention;
using Clarity.Analysis.Prevention.Models;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Tests.Prevention;

public sealed class RootCauseRuleLibraryTests
{
    private static PatternSummary Pattern(ErrorTaxonomyCode code, PatternTrend trend = PatternTrend.Increasing) => new()
    {
        PatternId = Guid.NewGuid(),
        TaxonomyCode = code,
        Occurrences = 19,
        GamesAffected = 14,
        GamesSampled = 20,
        Trend = trend,
        Impact = 0.75m,
    };

    private static RootCauseEvidence Evidence(ErrorTaxonomyCode code, string key, decimal ratio) => new()
    {
        Pattern = Pattern(code),
        EvidenceRatios = new Dictionary<string, decimal> { [key] = ratio },
    };

    /// <summary>Spec §17.1's canonical worked example, verbatim.</summary>
    [Fact]
    public void TryMatch_LowValueGanksWithHighWavePushProximity_MatchesCanonicalRule()
    {
        var evidence = Evidence(ErrorTaxonomyCode.GankError, "WavePushProximityRatio", 0.73m);

        var match = RootCauseRuleLibrary.TryMatch(evidence);

        Assert.NotNull(match);
        Assert.Equal(RootCauseRuleLibrary.WaveStateNeglectCode, match.Code);
        Assert.Equal("Doesn't evaluate wave state before committing", match.Cause);
        Assert.Equal("Prioritizes immediate action over map-state check", match.RootCause);
    }

    [Fact]
    public void TryMatch_WavePushProximityBelowThreshold_DoesNotMatch()
    {
        var evidence = Evidence(ErrorTaxonomyCode.GankError, "WavePushProximityRatio", 0.65m);

        Assert.Null(RootCauseRuleLibrary.TryMatch(evidence));
    }

    [Fact]
    public void TryMatch_ExactlyAtThreshold_Matches()
    {
        var evidence = Evidence(ErrorTaxonomyCode.GankError, "WavePushProximityRatio", 0.70m);

        Assert.NotNull(RootCauseRuleLibrary.TryMatch(evidence));
    }

    [Fact]
    public void TryMatch_HighWavePushProximityButWrongTaxonomyCode_DoesNotMatch()
    {
        var evidence = Evidence(ErrorTaxonomyCode.ObjectiveError, "WavePushProximityRatio", 0.90m);

        Assert.Null(RootCauseRuleLibrary.TryMatch(evidence));
    }

    [Fact]
    public void TryMatch_GankErrorWithNoEvidenceSupplied_DoesNotMatch()
    {
        var evidence = new RootCauseEvidence { Pattern = Pattern(ErrorTaxonomyCode.GankError), EvidenceRatios = new Dictionary<string, decimal>() };

        Assert.Null(RootCauseRuleLibrary.TryMatch(evidence));
    }

    [Fact]
    public void TryMatch_VisionErrorWithHighNoWardRatio_MatchesReactiveVisionRule()
    {
        var evidence = Evidence(ErrorTaxonomyCode.VisionError, "NoRecentWardRatio", 0.80m);

        var match = RootCauseRuleLibrary.TryMatch(evidence);

        Assert.NotNull(match);
        Assert.Equal(RootCauseRuleLibrary.ReactiveVisionCode, match.Code);
    }

    [Fact]
    public void TryMatch_VisionErrorWithLowNoWardRatio_DoesNotMatch()
    {
        var evidence = Evidence(ErrorTaxonomyCode.VisionError, "NoRecentWardRatio", 0.30m);

        Assert.Null(RootCauseRuleLibrary.TryMatch(evidence));
    }

    [Fact]
    public void TryMatch_ResetErrorWithHighLowGoldRatio_MatchesRoutineResetRule()
    {
        var evidence = Evidence(ErrorTaxonomyCode.ResetError, "LowGoldResetRatio", 0.85m);

        var match = RootCauseRuleLibrary.TryMatch(evidence);

        Assert.NotNull(match);
        Assert.Equal(RootCauseRuleLibrary.RoutineResetCode, match.Code);
    }

    [Fact]
    public void TryMatch_ResetErrorWithLowLowGoldRatio_DoesNotMatch()
    {
        var evidence = Evidence(ErrorTaxonomyCode.ResetError, "LowGoldResetRatio", 0.20m);

        Assert.Null(RootCauseRuleLibrary.TryMatch(evidence));
    }

    [Fact]
    public void TryMatch_EveryMatch_CarriesAConfidenceValue()
    {
        var evidence = Evidence(ErrorTaxonomyCode.GankError, "WavePushProximityRatio", 0.90m);

        var match = RootCauseRuleLibrary.TryMatch(evidence);

        Assert.NotNull(match);
        Assert.InRange(match.Confidence.Value, 0m, 1m);
    }
}
