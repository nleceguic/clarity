namespace Clarity.Analysis.Decisions.Models;

/// <summary>
/// Spec §14.2's "risk/reward/opportunity cost" heuristic breakdown. Each axis is a decimal roughly
/// in [0,1] — MVP-simple, type-level heuristics (documented per decision type in
/// <see cref="Decisions.DecisionScorer"/>), not yet instance-tuned (e.g. a dragon-soul-point contest
/// scores the same Reward baseline as a routine early dragon). Not persisted to the existing
/// analysis.decision_points schema (Spec §12 has no columns for it) — available on the in-memory
/// score result for the Error Engine (Phase 10+) and API layer to consume later.
/// </summary>
public sealed record RiskRewardBreakdown
{
    public required decimal Risk { get; init; }
    public required decimal Reward { get; init; }
    public required decimal OpportunityCost { get; init; }
}
