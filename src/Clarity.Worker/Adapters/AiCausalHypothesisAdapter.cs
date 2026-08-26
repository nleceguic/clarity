using Clarity.AiCoach.Anthropic;
using Clarity.Analysis.Prevention;
using Clarity.Analysis.Prevention.Models;
using Clarity.Domain.ValueObjects;

namespace Clarity.Worker.Adapters;

/// <summary>
/// The real <see cref="IAiCausalHypothesisProvider"/> implementation (Spec §17.1's AI fallback,
/// promised since Phase 12) — lives in Clarity.Worker specifically so Clarity.Analysis never needs a
/// reference to Clarity.AiCoach; this adapter is the only thing that bridges the two, calling into
/// Clarity.AiCoach's low-level <see cref="IAnthropicClient"/> directly (not <c>ICoachService</c>,
/// which is player-Q&amp;A-shaped and citation-guardrailed against structured context ids — a root-
/// cause hypothesis has no such id-bearing context, just aggregate pattern statistics).
///
/// Same two guardrail principles as the Coach's own prompt (Spec §19.2), applied to this narrower
/// shape:
/// - Never trust a model-reported confidence number — <see cref="FixedHypothesisConfidence"/> is
///   assigned by this code, not parsed from the model's text.
/// - The model is explicitly instructed to say it cannot determine a cause rather than speculate
///   past what the given statistics support, and that exact sentence is detected and mapped to
///   <see cref="AiCausalHypothesisResult.IsAvailable"/> = false, never surfaced as a real hypothesis.
/// </summary>
public sealed class AiCausalHypothesisAdapter(IAnthropicClient anthropicClient) : IAiCausalHypothesisProvider
{
    /// <summary>
    /// Fixed confidence for every AI-generated hypothesis that is surfaced at all — deliberately
    /// moderate, and deliberately NOT derived from anything the model says (an LLM has no calibrated
    /// notion of its own probability of being right, and asking it for one would just relocate the
    /// "never invent a numeric probability" problem instead of solving it).
    /// </summary>
    public const decimal FixedHypothesisConfidence = 0.5m;

    public const string CannotDetermineSentence = "Cannot determine a plausible root cause from the given statistics.";

    public async Task<AiCausalHypothesisResult> GetHypothesisAsync(RootCauseEvidence evidence, CancellationToken cancellationToken = default)
    {
        var systemPrompt = BuildSystemPrompt();
        var userMessage = BuildUserMessage(evidence);

        var result = await anthropicClient.SendMessageAsync(systemPrompt, userMessage, cancellationToken);

        if (result is not AnthropicResult.Success success)
        {
            return Unavailable();
        }

        var text = success.Text.Trim();
        return text.Contains(CannotDetermineSentence, StringComparison.OrdinalIgnoreCase)
            ? Unavailable()
            : new AiCausalHypothesisResult { IsAvailable = true, CauseDescription = text, Confidence = new Confidence(FixedHypothesisConfidence) };
    }

    private static AiCausalHypothesisResult Unavailable() =>
        new() { IsAvailable = false, CauseDescription = null, Confidence = new Confidence(0m) };

    private static string BuildSystemPrompt() => $"""
        You are helping hypothesize a likely root cause for a recurring gameplay pattern in a League
        of Legends jungle coaching product, based ONLY on the aggregate statistics given to you. You
        are consulted only as a fallback, after a deterministic rule-based system found no match for
        this pattern — so your answer is always explicitly labelled as an AI-generated hypothesis by
        the calling system, never asserted as settled fact.

        Rules:
        1. Base your hypothesis only on the pattern statistics given in the user message. Do not
           invent additional evidence, numbers, or specifics not present in that data.
        2. Do not state a numeric confidence, probability, or percentage anywhere in your answer —
           the calling system assigns confidence itself and will discard any number you provide.
        3. If the given statistics are too sparse or ambiguous to support any plausible hypothesis,
           respond with exactly this sentence and nothing else: "{CannotDetermineSentence}"
        4. Otherwise, respond with one or two sentences describing a plausible underlying cause,
           explicitly phrased as a hypothesis (e.g. "This may indicate...", "This is consistent
           with...") rather than a certain diagnosis.
        """;

    private static string BuildUserMessage(RootCauseEvidence evidence)
    {
        var pattern = evidence.Pattern;
        var ratios = evidence.EvidenceRatios.Count == 0
            ? "none"
            : string.Join(", ", evidence.EvidenceRatios.Select(kv => FormattableString.Invariant($"{kv.Key}={kv.Value:0.00}")));

        return FormattableString.Invariant($"""
            Pattern statistics:
            - taxonomyCode: {pattern.TaxonomyCode}
            - occurrences: {pattern.Occurrences}
            - gamesAffected: {pattern.GamesAffected}
            - gamesSampled: {pattern.GamesSampled}
            - trend: {pattern.Trend}
            - impact: {pattern.Impact:0.00}
            - additional evidence ratios: {ratios}
            """);
    }
}
