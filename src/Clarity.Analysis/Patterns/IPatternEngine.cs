using Clarity.Analysis.Patterns.Models;

namespace Clarity.Analysis.Patterns;

public interface IPatternEngine
{
    /// <summary>
    /// Pure — no I/O, no AI/LLM call (Spec §16 is explicit: pattern detection is deterministic
    /// statistics only). Groups <paramref name="matches"/>' <see cref="ErrorOccurrence"/> records by
    /// <see cref="ErrorOccurrence.TaxonomyCode"/> and computes occurrence count, games-affected ratio,
    /// trend, and impact per REQ-PATTERN-001. Returns <see cref="InsufficientDataResult"/>, not a
    /// computed list, when <paramref name="matches"/> has fewer than <paramref name="minimumSample"/>
    /// entries.
    ///
    /// This method does not know about a player id or the database — the caller (Clarity.Persistence/
    /// Clarity.Worker) is responsible for fetching a player's Error records across their analyzed
    /// matches and supplying them here already grouped by match, matching every prior phase's
    /// established split (Clarity.Analysis stays pure; I/O and entity mapping live in the composition
    /// layers per the module dependency rules).
    /// </summary>
    PatternComputationResult ComputeErrorPatterns(IReadOnlyList<MatchErrorSample> matches, int minimumSample = 10);

    /// <summary>Strength-side mirror of <see cref="ComputeErrorPatterns"/> — identical algorithm, grouped by <see cref="StrengthOccurrence.Category"/> instead of a taxonomy code (Spec §16: "Strength patterns use the identical pipeline").</summary>
    PatternComputationResult ComputeStrengthPatterns(IReadOnlyList<MatchStrengthSample> matches, int minimumSample = 10);
}
