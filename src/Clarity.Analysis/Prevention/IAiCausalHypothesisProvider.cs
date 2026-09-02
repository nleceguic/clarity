using Clarity.Analysis.Prevention.Models;

namespace Clarity.Analysis.Prevention;

/// <summary>
/// The seam <see cref="IRootCauseEngine"/> falls back to when no deterministic
/// <see cref="RootCauseRuleLibrary"/> rule matches (Spec §17.1). Deliberately defined here, in
/// Clarity.Analysis, rather than referencing Clarity.AiCoach directly — Clarity.Analysis must never
/// depend on Clarity.AiCoach (Spec §21.1's module dependency rules, enforced by the architecture
/// test). Phase 15 will provide the real implementation as a Clarity.Worker-level adapter wrapping
/// Clarity.AiCoach, registered via DI against this exact interface — no change to Clarity.Analysis
/// required when that happens. This phase registers only
/// <see cref="DefaultUnavailableCausalHypothesisProvider"/>; do not implement real AI logic here.
/// </summary>
public interface IAiCausalHypothesisProvider
{
    Task<AiCausalHypothesisResult> GetHypothesisAsync(RootCauseEvidence evidence, string locale = "en", CancellationToken cancellationToken = default);
}
