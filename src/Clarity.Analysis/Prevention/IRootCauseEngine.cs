using Clarity.Analysis.Prevention.Models;

namespace Clarity.Analysis.Prevention;

public interface IRootCauseEngine
{
    /// <summary>
    /// Spec §17.1's resolution order: try <see cref="RootCauseRuleLibrary"/> first; only when no rule
    /// matches does this fall back to the injected <see cref="IAiCausalHypothesisProvider"/>. Always
    /// returns a populated <see cref="RootCauseResult"/> — never null, never a silently-omitted cause.
    /// </summary>
    Task<RootCauseResult> DetermineRootCauseAsync(RootCauseEvidence evidence, string locale = "en", CancellationToken cancellationToken = default);
}
