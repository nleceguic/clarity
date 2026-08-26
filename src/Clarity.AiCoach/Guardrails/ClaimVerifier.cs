using System.Text.RegularExpressions;

namespace Clarity.AiCoach.Guardrails;

/// <summary>Result of one <see cref="ClaimVerifier.Verify"/> call.</summary>
public sealed record ClaimVerificationResult(bool IsValid, string? FailureReason, IReadOnlyList<Guid> CitedIds)
{
    public static ClaimVerificationResult Passed(IReadOnlyList<Guid> citedIds) => new(true, null, citedIds);

    public static ClaimVerificationResult Failed(string reason, IReadOnlyList<Guid> citedIds) => new(false, reason, citedIds);
}

/// <summary>
/// Post-processing guardrail (Spec §19.2 step 3) — parses every <c>[cite:ID]</c> tag out of the
/// model's response and cross-checks it against the ids actually present in the context sent for
/// this request. This is the ONLY thing that decides whether an answer is trusted; the system prompt
/// (<see cref="SystemPromptTemplates"/>) is a request to the model, not an enforcement mechanism.
///
/// Two failure modes:
/// - A cited id that is not in <c>allowedIds</c> — a hallucinated citation.
/// - Zero citations at all on a response with substantive content and no explicit
///   "<see cref="SystemPromptTemplates.CannotDetermineSentence"/>" — an uncited factual claim.
///
/// A response is exempt from the "must cite something" check only when it is (or reduces to, once
/// citation tags are stripped) the exact cannot-determine sentence — anything else is treated as an
/// attempt to state a fact and must carry at least one citation.
/// </summary>
public static class ClaimVerifier
{
    /// <summary>Below this length (citation tags stripped), a response with no citations is treated as non-substantive (e.g. a bare acknowledgement) rather than an uncited claim.</summary>
    public const int MinimumSubstantiveLength = 20;

    private static readonly Regex CitationPattern = new(@"\[cite:([0-9a-fA-F\-]{36})\]", RegexOptions.Compiled);

    public static ClaimVerificationResult Verify(string responseText, IReadOnlyCollection<Guid> allowedIds)
    {
        var citedIds = new List<Guid>();
        var hallucinatedTokens = new List<string>();

        foreach (Match match in CitationPattern.Matches(responseText))
        {
            var rawId = match.Groups[1].Value;
            if (Guid.TryParse(rawId, out var id) && allowedIds.Contains(id))
            {
                citedIds.Add(id);
            }
            else
            {
                hallucinatedTokens.Add(rawId);
            }
        }

        if (hallucinatedTokens.Count > 0)
        {
            return ClaimVerificationResult.Failed(
                $"Response cited id(s) not present in the supplied context: {string.Join(", ", hallucinatedTokens)}", citedIds);
        }

        if (responseText.Contains(SystemPromptTemplates.CannotDetermineSentence, StringComparison.OrdinalIgnoreCase))
        {
            return ClaimVerificationResult.Passed(citedIds);
        }

        if (citedIds.Count == 0 && HasSubstantiveContent(responseText))
        {
            return ClaimVerificationResult.Failed("Response makes a substantive claim with no citation at all.", citedIds);
        }

        return ClaimVerificationResult.Passed(citedIds);
    }

    private static bool HasSubstantiveContent(string responseText) =>
        CitationPattern.Replace(responseText, string.Empty).Trim().Length >= MinimumSubstantiveLength;
}
