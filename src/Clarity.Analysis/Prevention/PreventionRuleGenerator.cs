namespace Clarity.Analysis.Prevention;

/// <summary>
/// Spec §17.2: template-driven prevention rule generation, keyed by the root-cause
/// <see cref="Models.RootCauseRuleMatch.Code"/> that <see cref="RootCauseRuleLibrary"/> produced. Pure,
/// no I/O, no AI — every template is a fixed string, deterministically selected.
/// </summary>
public static class PreventionRuleGenerator
{
    /// <summary>Spec §17.2's canonical RULE #03, verbatim, generated automatically whenever <see cref="RootCauseRuleLibrary.WaveStateNeglectCode"/> is the detected root cause.</summary>
    public const string WaveStateNeglectRule =
        "Before ganking:\n" +
        "1. Check wave state\n" +
        "2. Check allied CC availability\n" +
        "3. Check enemy jungler information\n" +
        "Require 2 of 3 conditions.\n" +
        "Goal: reduce low-value ganks below 0.5/game.";

    public const string ReactiveVisionRule =
        "Before contesting a skirmish, objective, or invade:\n" +
        "1. Check for a ward already covering the area\n" +
        "2. Place a ward if none exists and time allows\n" +
        "Require vision confirmed or freshly placed before committing.\n" +
        "Goal: pair vision with commitment, not react to its absence afterward.";

    public const string RoutineResetRule =
        "Before recalling:\n" +
        "1. Check current gold against the next meaningful item/upgrade threshold\n" +
        "2. Check whether a nearby camp or objective is worth clearing first\n" +
        "Require the gold threshold met, unless a clear/objective is imminent.\n" +
        "Goal: make resets value-driven rather than habitual.";

    /// <summary>Returns the template for <paramref name="rootCauseCode"/>, or null when no template exists for that code (a rule library code with no matching template is a configuration gap to fix, not to paper over with a generic fallback).</summary>
    public static string? GenerateRuleDescription(string rootCauseCode) => rootCauseCode switch
    {
        RootCauseRuleLibrary.WaveStateNeglectCode => WaveStateNeglectRule,
        RootCauseRuleLibrary.ReactiveVisionCode => ReactiveVisionRule,
        RootCauseRuleLibrary.RoutineResetCode => RoutineResetRule,
        _ => null,
    };
}
