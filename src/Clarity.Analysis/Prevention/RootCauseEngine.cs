using Clarity.Analysis.Prevention.Models;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Prevention;

/// <summary>
/// Spec §17.1: "Pattern→Cause is INFERRED via a deterministic rule library first... only when no
/// deterministic rule matches with sufficient confidence does the pipeline fall back to an AI-assisted
/// causal hypothesis, which is then explicitly labelled AI-INTERPRETED and shown with lower confidence
/// than a rule-matched cause." A third state this phase adds explicitly: when the AI fallback is
/// ALSO unavailable (this phase's only registered provider,
/// <see cref="DefaultUnavailableCausalHypothesisProvider"/>, always is), the result is
/// <see cref="MetricClassification.Unavailable"/> — never a silently-dropped root cause.
/// </summary>
public sealed class RootCauseEngine(IAiCausalHypothesisProvider aiCausalHypothesisProvider) : IRootCauseEngine
{
    public const string UnavailableCauseDescription = "Root cause unknown — no rule matched and AI fallback is not yet available.";
    public const string UnavailableCauseDescriptionEs = "Causa raíz desconocida — ninguna regla coincidió y el respaldo de IA aún no está disponible.";

    public async Task<RootCauseResult> DetermineRootCauseAsync(RootCauseEvidence evidence, string locale = "en", CancellationToken cancellationToken = default)
    {
        var ruleMatch = RootCauseRuleLibrary.TryMatch(evidence);
        if (ruleMatch is not null)
        {
            return new RootCauseResult
            {
                CauseDescription = ruleMatch.RootCause,
                IntermediateCause = ruleMatch.Cause,
                Classification = MetricClassification.Inferred,
                Confidence = ruleMatch.Confidence,
                RuleCode = ruleMatch.Code,
            };
        }

        var aiResult = await aiCausalHypothesisProvider.GetHypothesisAsync(evidence, locale, cancellationToken);
        if (aiResult.IsAvailable && aiResult.CauseDescription is not null)
        {
            return new RootCauseResult
            {
                CauseDescription = aiResult.CauseDescription,
                Classification = MetricClassification.AiInterpreted,
                Confidence = aiResult.Confidence,
            };
        }

        return new RootCauseResult
        {
            CauseDescription = locale == "es" ? UnavailableCauseDescriptionEs : UnavailableCauseDescription,
            Classification = MetricClassification.Unavailable,
            Confidence = new Confidence(0m),
        };
    }
}
