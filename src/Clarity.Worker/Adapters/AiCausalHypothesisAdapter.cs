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
    public const string CannotDetermineSentenceEs = "No se puede determinar una causa raíz plausible a partir de las estadísticas dadas.";

    public async Task<AiCausalHypothesisResult> GetHypothesisAsync(RootCauseEvidence evidence, string locale = "en", CancellationToken cancellationToken = default)
    {
        var systemPrompt = locale == "es" ? BuildSystemPromptEs() : BuildSystemPrompt();
        var userMessage = BuildUserMessage(evidence);

        var result = await anthropicClient.SendMessageAsync(systemPrompt, userMessage, cancellationToken);

        if (result is not AnthropicResult.Success success)
        {
            return Unavailable();
        }

        var text = success.Text.Trim();
        var cannotDetermine = locale == "es" ? CannotDetermineSentenceEs : CannotDetermineSentence;
        return text.Contains(cannotDetermine, StringComparison.OrdinalIgnoreCase)
            ? Unavailable()
            : new AiCausalHypothesisResult { IsAvailable = true, CauseDescription = text, Confidence = new Confidence(FixedHypothesisConfidence) };
    }

    private static AiCausalHypothesisResult Unavailable() =>
        new() { IsAvailable = false, CauseDescription = null, Confidence = new Confidence(0m) };

    private static string BuildSystemPrompt() => $"""
        You are helping a League of Legends jungle player understand a recurring gameplay pattern
        Clarity detected in their matches, based ONLY on the aggregate statistics given to you. You
        are consulted only as a fallback, after a deterministic rule-based system found no match for
        this pattern — so your answer is always explicitly labelled as an AI-generated hypothesis by
        the calling system, never asserted as settled fact.

        Rules:
        1. Base everything only on the pattern statistics given in the user message. Do not invent
           additional evidence, numbers, or specifics not present in that data.
        2. Do not state a numeric confidence, probability, or percentage anywhere in your answer —
           the calling system assigns confidence itself and will discard any number you provide.
        3. If the given statistics are too sparse or ambiguous to support any plausible hypothesis,
           respond with exactly this sentence and nothing else: "{CannotDetermineSentence}"
        4. Otherwise, write your answer as two or three short paragraphs, in this order:
           a. One paragraph naming a plausible underlying cause, explicitly phrased as a hypothesis
              (e.g. "This may indicate...", "This is consistent with...") — concrete enough to be
              useful (name the specific in-game moment or habit you suspect, e.g. "not checking wave
              state before committing to a gank"), never a certain diagnosis.
           b. A short paragraph noting what the frequency/trend given in the statistics suggests (e.g.
              whether this looks like a one-off vs. a recurring habit) — only include this if the
              statistics actually support a specific observation, and never invent numbers not given.
           c. A final paragraph that starts with the exact word "Goal:" followed by ONE concrete,
              specific, actionable recommendation the player can actually follow in their next games —
              a real behavioral checkpoint tied to the specific taxonomy code and hypothesis (e.g. what
              exactly to check, and when, before taking the risky action), not a vague "watch for this
              and see if it holds up." Make it something the player can consciously do in-game.
        """;

    private static string BuildSystemPromptEs() => $"""
        Estás ayudando a un jugador de jungla de League of Legends a entender un patrón de juego
        recurrente que Clarity detectó en sus partidas, basándote ÚNICAMENTE en las estadísticas
        agregadas que se te dan. Solo se te consulta como respaldo, después de que un sistema
        determinista basado en reglas no encontrara ninguna coincidencia para este patrón — así que tu
        respuesta siempre se etiqueta explícitamente como una hipótesis generada por IA por el sistema
        que te llama, nunca como un hecho establecido.

        Reglas:
        1. Basa todo únicamente en las estadísticas del patrón dadas en el mensaje del usuario. No
           inventes evidencia adicional, números o detalles que no estén presentes en esos datos.
        2. No indiques ninguna confianza numérica, probabilidad o porcentaje en ningún punto de tu
           respuesta — el sistema que te llama asigna la confianza por su cuenta y descartará
           cualquier número que proporciones.
        3. Si las estadísticas dadas son demasiado escasas o ambiguas para respaldar cualquier
           hipótesis plausible, responde exactamente con esta frase y nada más: "{CannotDetermineSentenceEs}"
        4. Si no, escribe tu respuesta en dos o tres párrafos cortos, en este orden:
           a. Un párrafo que nombre una causa subyacente plausible, expresada explícitamente como
              hipótesis (p. ej. "Esto puede indicar...", "Esto es coherente con..."), lo bastante
              concreta para ser útil (nombra el momento o hábito de juego concreto que sospechas, p.
              ej. "no comprobar el estado de la wave antes de comprometerte a un gank"), nunca un
              diagnóstico certero.
           b. Un párrafo corto sobre lo que sugiere la frecuencia/tendencia de las estadísticas dadas
              (p. ej. si parece algo puntual o un hábito recurrente) — inclúyelo solo si las
              estadísticas realmente respaldan una observación concreta, y nunca inventes números que
              no se te dieron.
           c. Un párrafo final que empiece exactamente con la palabra "Objetivo:" seguida de UNA
              recomendación concreta, específica y accionable que el jugador pueda seguir de verdad en
              sus próximas partidas — un chequeo de comportamiento real ligado al código de patrón y a
              la hipótesis concretos (p. ej. qué comprobar exactamente, y cuándo, antes de tomar la
              acción de riesgo), no un vago "vigila esto y comprueba si se confirma". Que sea algo que
              el jugador pueda hacer conscientemente en partida. Responde siempre en castellano.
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
            - confidence: {(pattern.Confidence is { } confidence ? confidence.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "unknown")}
            - additional evidence ratios: {ratios}
            """);
    }
}
