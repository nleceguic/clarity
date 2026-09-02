using Clarity.Analysis.Prevention;
using Clarity.Analysis.Prevention.Models;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Tests.Prevention;

public sealed class RootCauseEngineTests
{
    private sealed class StubAvailableProvider(string cause, decimal confidence) : IAiCausalHypothesisProvider
    {
        public bool WasCalled { get; private set; }

        public Task<AiCausalHypothesisResult> GetHypothesisAsync(RootCauseEvidence evidence, string locale = "en", CancellationToken cancellationToken = default)
        {
            WasCalled = true;
            return Task.FromResult(new AiCausalHypothesisResult { IsAvailable = true, CauseDescription = cause, Confidence = new Confidence(confidence) });
        }
    }

    private static PatternSummary Pattern(ErrorTaxonomyCode code) => new()
    {
        PatternId = Guid.NewGuid(),
        TaxonomyCode = code,
        Occurrences = 19,
        GamesAffected = 14,
        GamesSampled = 20,
        Trend = PatternTrend.Increasing,
        Impact = 0.75m,
    };

    [Fact]
    public async Task DetermineRootCauseAsync_RuleMatches_ReturnsInferredClassification()
    {
        var engine = new RootCauseEngine(new DefaultUnavailableCausalHypothesisProvider());
        var evidence = new RootCauseEvidence
        {
            Pattern = Pattern(ErrorTaxonomyCode.GankError),
            EvidenceRatios = new Dictionary<string, decimal> { ["WavePushProximityRatio"] = 0.73m },
        };

        var result = await engine.DetermineRootCauseAsync(evidence);

        Assert.Equal(MetricClassification.Inferred, result.Classification);
        Assert.Equal("Prioritizes immediate action over map-state check", result.CauseDescription);
        Assert.Equal("Doesn't evaluate wave state before committing", result.IntermediateCause);
    }

    [Fact]
    public async Task DetermineRootCauseAsync_RuleMatches_NeverCallsTheAiProvider()
    {
        var provider = new StubAvailableProvider("should never be used", 0.5m);
        var engine = new RootCauseEngine(provider);
        var evidence = new RootCauseEvidence
        {
            Pattern = Pattern(ErrorTaxonomyCode.GankError),
            EvidenceRatios = new Dictionary<string, decimal> { ["WavePushProximityRatio"] = 0.90m },
        };

        await engine.DetermineRootCauseAsync(evidence);

        Assert.False(provider.WasCalled);
    }

    /// <summary>The explicit "never silently omitted" requirement: no rule match + the default-unavailable provider must still yield a populated, clearly-flagged result.</summary>
    [Fact]
    public async Task DetermineRootCauseAsync_NoRuleMatchesAndAiFallbackUnavailable_ReturnsExplicitUnavailableResult()
    {
        var engine = new RootCauseEngine(new DefaultUnavailableCausalHypothesisProvider());
        var evidence = new RootCauseEvidence
        {
            Pattern = Pattern(ErrorTaxonomyCode.GankError),
            EvidenceRatios = new Dictionary<string, decimal>(), // no evidence — no rule can match
        };

        var result = await engine.DetermineRootCauseAsync(evidence);

        Assert.Equal(MetricClassification.Unavailable, result.Classification);
        Assert.Equal(RootCauseEngine.UnavailableCauseDescription, result.CauseDescription);
        Assert.Equal(0m, result.Confidence.Value);
    }

    [Fact]
    public async Task DetermineRootCauseAsync_NoRuleMatchesButAiProviderIsAvailable_ReturnsAiInterpretedClassification()
    {
        var provider = new StubAvailableProvider("a hypothetical future AI hypothesis", 0.45m);
        var engine = new RootCauseEngine(provider);
        var evidence = new RootCauseEvidence { Pattern = Pattern(ErrorTaxonomyCode.TempoError), EvidenceRatios = new Dictionary<string, decimal>() };

        var result = await engine.DetermineRootCauseAsync(evidence);

        Assert.Equal(MetricClassification.AiInterpreted, result.Classification);
        Assert.Equal("a hypothetical future AI hypothesis", result.CauseDescription);
        Assert.Equal(0.45m, result.Confidence.Value);
    }

    [Fact]
    public async Task DetermineRootCauseAsync_AiInterpretedResult_HasLowerConfidenceThanARuleMatch()
    {
        // Spec §17.1: AI-assisted hypotheses are "shown with lower confidence than a rule-matched cause."
        var ruleEngine = new RootCauseEngine(new DefaultUnavailableCausalHypothesisProvider());
        var ruleEvidence = new RootCauseEvidence
        {
            Pattern = Pattern(ErrorTaxonomyCode.GankError),
            EvidenceRatios = new Dictionary<string, decimal> { ["WavePushProximityRatio"] = 0.90m },
        };
        var ruleResult = await ruleEngine.DetermineRootCauseAsync(ruleEvidence);

        var aiEngine = new RootCauseEngine(new StubAvailableProvider("hypothesis", 0.45m));
        var aiEvidence = new RootCauseEvidence { Pattern = Pattern(ErrorTaxonomyCode.TempoError), EvidenceRatios = new Dictionary<string, decimal>() };
        var aiResult = await aiEngine.DetermineRootCauseAsync(aiEvidence);

        Assert.True(aiResult.Confidence.Value < ruleResult.Confidence.Value);
    }
}
