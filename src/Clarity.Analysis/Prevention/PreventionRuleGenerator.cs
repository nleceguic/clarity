using Clarity.Domain.Enums;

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

    /// <summary>Spanish translations of the three canonical rules above — same three fixed templates, not machine-translated at request time.</summary>
    public const string WaveStateNeglectRuleEs =
        "Antes de ganquear:\n" +
        "1. Revisa el estado de la wave\n" +
        "2. Revisa la disponibilidad de CC aliado\n" +
        "3. Revisa la información sobre el jungla enemigo\n" +
        "Exige 2 de 3 condiciones.\n" +
        "Objetivo: reducir los ganks de bajo valor por debajo de 0.5/partida.";

    public const string ReactiveVisionRuleEs =
        "Antes de disputar una escaramuza, un objetivo o una invasión:\n" +
        "1. Comprueba si ya hay una ward cubriendo la zona\n" +
        "2. Coloca una ward si no hay ninguna y hay tiempo\n" +
        "Exige visión confirmada o recién colocada antes de comprometerte.\n" +
        "Objetivo: emparejar visión con el compromiso, no reaccionar a su ausencia después.";

    public const string RoutineResetRuleEs =
        "Antes de hacer recall:\n" +
        "1. Compara tu oro actual con el próximo umbral significativo de objeto/mejora\n" +
        "2. Comprueba si vale la pena limpiar antes un campamento u objetivo cercano\n" +
        "Exige que se cumpla el umbral de oro, salvo que una limpieza/objetivo sea inminente.\n" +
        "Objetivo: que los resets estén guiados por valor, no por costumbre.";

    /// <summary>Returns the template for <paramref name="rootCauseCode"/> in the requested locale, or
    /// null when no template exists for that code (a rule library code with no matching template is a
    /// configuration gap to fix, not to paper over with a generic fallback).</summary>
    public static string? GenerateRuleDescription(string rootCauseCode, string locale = "en") => (rootCauseCode, locale) switch
    {
        (RootCauseRuleLibrary.WaveStateNeglectCode, "es") => WaveStateNeglectRuleEs,
        (RootCauseRuleLibrary.WaveStateNeglectCode, _) => WaveStateNeglectRule,
        (RootCauseRuleLibrary.ReactiveVisionCode, "es") => ReactiveVisionRuleEs,
        (RootCauseRuleLibrary.ReactiveVisionCode, _) => ReactiveVisionRule,
        (RootCauseRuleLibrary.RoutineResetCode, "es") => RoutineResetRuleEs,
        (RootCauseRuleLibrary.RoutineResetCode, _) => RoutineResetRule,
        _ => null,
    };

    /// <summary>
    /// Display labels for <see cref="ErrorTaxonomyCode"/>, used only to phrase the AI-hypothesis
    /// prevention rule below in plain language instead of the raw PascalCase enum name.
    /// </summary>
    private static readonly IReadOnlyDictionary<ErrorTaxonomyCode, (string En, string Es)> TaxonomyLabels =
        new Dictionary<ErrorTaxonomyCode, (string, string)>
        {
            [ErrorTaxonomyCode.TempoError] = ("tempo error", "error de tempo"),
            [ErrorTaxonomyCode.PathingError] = ("pathing error", "error de pathing"),
            [ErrorTaxonomyCode.GankError] = ("gank error", "error de gank"),
            [ErrorTaxonomyCode.ObjectiveError] = ("objective error", "error de objetivo"),
            [ErrorTaxonomyCode.VisionError] = ("vision error", "error de visión"),
            [ErrorTaxonomyCode.InformationError] = ("information error", "error de información"),
            [ErrorTaxonomyCode.MechanicalError] = ("mechanical error", "error mecánico"),
            [ErrorTaxonomyCode.PositioningError] = ("positioning error", "error de posicionamiento"),
            [ErrorTaxonomyCode.OverforceGreed] = ("overforcing/greed", "sobreforzar/codicia"),
            [ErrorTaxonomyCode.Chase] = ("chase error", "error de persecución"),
            [ErrorTaxonomyCode.ResetError] = ("reset error", "error de reset"),
            [ErrorTaxonomyCode.ResourceAllocationError] = ("resource allocation error", "error de asignación de recursos"),
            [ErrorTaxonomyCode.AdvantageConversionError] = ("advantage conversion error", "error al convertir ventaja"),
        };

    /// <summary>
    /// A real prevention rule generated for an <see cref="Domain.Enums.MetricClassification.AiInterpreted"/>
    /// root cause — the case <see cref="GenerateRuleDescription"/> above always returns null for, since
    /// that classification never carries a <see cref="Models.RootCauseRuleMatch.Code"/> to key a
    /// deterministic template on (see <see cref="RootCauseEngine"/>'s doc comment). This prepends only
    /// the deterministic facts this code actually knows (taxonomy label, occurrence/sample counts) as a
    /// framing line, then passes through the AI's own already-hedged, multi-paragraph hypothesis
    /// (<paramref name="causeDescription"/>) verbatim — the AI is instructed (see
    /// <c>AiCausalHypothesisAdapter</c>) to end its own text with a "Goal:"/"Objetivo:" line containing
    /// a concrete, taxonomy-specific recommendation, so this method does NOT append a second, generic
    /// one of its own (Clarity.Api's TrainingController still splits on that line, wherever it lands).
    /// </summary>
    public static string GenerateFromAiHypothesis(
        ErrorTaxonomyCode taxonomyCode, int occurrences, int gamesSampled, string causeDescription, string locale = "en")
    {
        var (labelEn, labelEs) = TaxonomyLabels.TryGetValue(taxonomyCode, out var labels) ? labels : (taxonomyCode.ToString(), taxonomyCode.ToString());

        return locale == "es"
            ? $"Tu patrón recurrente de {labelEs} ({occurrences} veces en {gamesSampled} partidas):\n\n{causeDescription}"
            : $"Your recurring {labelEn} pattern ({occurrences}x across {gamesSampled} games):\n\n{causeDescription}";
    }
}
