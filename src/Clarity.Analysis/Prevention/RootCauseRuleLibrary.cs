using Clarity.Analysis.Prevention.Models;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Prevention;

/// <summary>
/// Spec §17.1's deterministic rule library — Pattern→Cause is INFERRED via these rules first; only
/// when none match with sufficient confidence does <see cref="IRootCauseEngine"/> fall back to an AI
/// hypothesis (Phase 15). Pure, no I/O, no AI (Principle 4).
///
/// Three rules, each following the identical evidence-threshold shape: a taxonomy code, a named
/// evidence ratio (supplied by the caller — see <see cref="RootCauseEvidence"/>'s doc comment for why
/// the underlying evidence itself isn't computed here), and a threshold.
/// </summary>
public static class RootCauseRuleLibrary
{
    /// <summary>Spec §17.1's own canonical numbers: "≥70% of flagged ganks occurred within 10s of a wave-push event."</summary>
    public const decimal WavePushGankThreshold = 0.70m;

    /// <summary>Own rule: vision errors where the player rarely had a ward down before the risky play.</summary>
    public const decimal NoRecentWardThreshold = 0.70m;

    /// <summary>Own rule: resets taken with too little gold banked to justify the trip, most of the time.</summary>
    public const decimal LowGoldResetThreshold = 0.70m;

    public const string WaveStateNeglectCode = "WAVE_STATE_NEGLECT";
    public const string ReactiveVisionCode = "REACTIVE_VISION";
    public const string RoutineResetCode = "ROUTINE_RESET";

    public static RootCauseRuleMatch? TryMatch(RootCauseEvidence evidence)
    {
        return TryWaveStateNeglect(evidence)
            ?? TryReactiveVision(evidence)
            ?? TryRoutineReset(evidence);
    }

    /// <summary>
    /// Spec §17.1's canonical worked example, verbatim: Symptom "Bad gank" → Pattern "Ganks into
    /// pushed waves" → Cause "Doesn't evaluate wave state before committing" → Root cause
    /// "Prioritizes immediate action over map-state check."
    /// </summary>
    private static RootCauseRuleMatch? TryWaveStateNeglect(RootCauseEvidence evidence)
    {
        if (evidence.Pattern.TaxonomyCode != ErrorTaxonomyCode.GankError)
        {
            return null;
        }

        if (!evidence.EvidenceRatios.TryGetValue("WavePushProximityRatio", out var ratio) || ratio < WavePushGankThreshold)
        {
            return null;
        }

        return new RootCauseRuleMatch
        {
            Code = WaveStateNeglectCode,
            Cause = "Doesn't evaluate wave state before committing",
            RootCause = "Prioritizes immediate action over map-state check",
            Confidence = new Confidence(0.80m),
        };
    }

    /// <summary>
    /// Own rule, same evidence-threshold shape: a recurring VISION_ERROR pattern where most flagged
    /// instances had no ward placed by the player in the lookback window before the risky decision
    /// (the exact evidence <see cref="Errors.ErrorClassifier"/>'s own VisionError overlay already
    /// checks per-decision — this rule asks whether that gap is the player's *habitual* pattern, not
    /// a one-off).
    /// </summary>
    private static RootCauseRuleMatch? TryReactiveVision(RootCauseEvidence evidence)
    {
        if (evidence.Pattern.TaxonomyCode != ErrorTaxonomyCode.VisionError)
        {
            return null;
        }

        if (!evidence.EvidenceRatios.TryGetValue("NoRecentWardRatio", out var ratio) || ratio < NoRecentWardThreshold)
        {
            return null;
        }

        return new RootCauseRuleMatch
        {
            Code = ReactiveVisionCode,
            Cause = "Commits to contested areas without placing or checking vision first",
            RootCause = "Treats vision as a reactive afterthought rather than a precondition for engaging",
            Confidence = new Confidence(0.75m),
        };
    }

    /// <summary>
    /// Own rule: a recurring RESET_ERROR pattern where most flagged resets happened with too little
    /// gold banked (the same signal <see cref="Errors.ErrorClassifier"/>'s PathingError overlay checks
    /// per-decision) — read across many games, this indicates the player resets on a fixed habit/timer
    /// rather than an actual value threshold.
    /// </summary>
    private static RootCauseRuleMatch? TryRoutineReset(RootCauseEvidence evidence)
    {
        if (evidence.Pattern.TaxonomyCode != ErrorTaxonomyCode.ResetError)
        {
            return null;
        }

        if (!evidence.EvidenceRatios.TryGetValue("LowGoldResetRatio", out var ratio) || ratio < LowGoldResetThreshold)
        {
            return null;
        }

        return new RootCauseRuleMatch
        {
            Code = RoutineResetCode,
            Cause = "Resets on a fixed time/rotation habit rather than a gold or power-spike threshold",
            RootCause = "Optimizes for routine over the actual value of the trip",
            Confidence = new Confidence(0.70m),
        };
    }
}
