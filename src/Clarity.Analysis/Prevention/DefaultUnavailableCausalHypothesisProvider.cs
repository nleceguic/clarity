using Clarity.Analysis.Prevention.Models;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Prevention;

/// <summary>
/// This phase's only registered <see cref="IAiCausalHypothesisProvider"/> — explicitly and always
/// unavailable. Exists so <see cref="IRootCauseEngine"/> has something to call without any real AI
/// logic living in Clarity.Analysis (that is Phase 15's job, wired from Clarity.Worker). Never
/// silently returns a fabricated cause — <see cref="AiCausalHypothesisResult.IsAvailable"/> is always
/// false here, and <see cref="RootCauseEngine"/> turns that into an explicit
/// <see cref="Domain.Enums.MetricClassification.Unavailable"/> result rather than omitting one.
/// </summary>
public sealed class DefaultUnavailableCausalHypothesisProvider : IAiCausalHypothesisProvider
{
    public Task<AiCausalHypothesisResult> GetHypothesisAsync(RootCauseEvidence evidence, string locale = "en", CancellationToken cancellationToken = default) =>
        Task.FromResult(new AiCausalHypothesisResult
        {
            IsAvailable = false,
            CauseDescription = null,
            Confidence = new Confidence(0m),
        });
}
