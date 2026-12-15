using System.Globalization;
using System.Text;
using Clarity.AiCoach.Anthropic;
using Clarity.AiCoach.Context;
using Clarity.AiCoach.Guardrails;
using Clarity.AiCoach.Observability;
using Clarity.Domain.Entities;
using Clarity.Domain.Knowledge;
using Clarity.Persistence.Repositories;

namespace Clarity.AiCoach;

/// <summary>
/// Spec §19: retrieves only already-materialized structured data (<see cref="ICoachContextBuilder"/>),
/// composes an LLM call with the Spec §19.2 guardrail system prompt, and verifies every citation in
/// the response before trusting it (<see cref="ClaimVerifier"/>) — retrying once with a stricter
/// prompt on failure, and falling back to an explicit "cannot determine" answer (never a possibly-
/// hallucinated one) if the retry also fails verification.
/// </summary>
public sealed class CoachService(
    ICoachContextBuilder contextBuilder,
    IAnthropicClient anthropicClient,
    IAiCoachInteractionRepository interactionRepository) : ICoachService
{
    /// <summary>Spec §19.2 step 3: "retry once with a stricter prompt... if it fails twice, return the guardrail-enforced 'cannot determine' response". Two attempts total, never more.</summary>
    public const int MaxAttempts = 2;

    public async Task<CoachAnswerResult> AskAsync(Guid playerId, string question, Guid? matchId, string locale = "en", CancellationToken cancellationToken = default)
    {
        var context = await contextBuilder.BuildAsync(playerId, matchId, cancellationToken);
        var userMessage = BuildUserMessage(question, context);
        var allowedIds = context.AllCitableIds.ToHashSet();

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var strict = attempt > 1;
            var systemPrompt = SystemPromptTemplates.BuildSystemPrompt(strict, locale);
            var llmResult = await anthropicClient.SendMessageAsync(systemPrompt, userMessage, cancellationToken);

            switch (llmResult)
            {
                case AnthropicResult.Success success:
                    var verification = ClaimVerifier.Verify(success.Text, allowedIds);
                    if (verification.IsValid)
                    {
                        await RecordInteractionAsync(playerId, question, success.Text, verification.CitedIds, guardrailFallbackUsed: false, cancellationToken);
                        CoachMetrics.Answers.Add(1, new KeyValuePair<string, object?>("outcome", "answered"));
                        return new CoachAnswerResult.Answered(success.Text, verification.CitedIds, GuardrailFallbackUsed: false);
                    }

                    if (attempt == MaxAttempts)
                    {
                        await RecordInteractionAsync(
                            playerId, question, SystemPromptTemplates.CannotDetermineSentence, [], guardrailFallbackUsed: true, cancellationToken);
                        CoachMetrics.Answers.Add(1, new KeyValuePair<string, object?>("outcome", "guardrail_fallback"));
                        return new CoachAnswerResult.Answered(SystemPromptTemplates.CannotDetermineSentence, [], GuardrailFallbackUsed: true);
                    }

                    continue; // one more attempt, with the strict prompt

                case AnthropicResult.RateLimited rateLimited:
                    CoachMetrics.Answers.Add(1, new KeyValuePair<string, object?>("outcome", "provider_unavailable"));
                    return new CoachAnswerResult.ProviderUnavailable(locale == "es"
                        ? (rateLimited.RetryAfter is { } retryAfterEs
                            ? $"El proveedor de IA está limitando peticiones; reinténtalo en {retryAfterEs.TotalSeconds:0}s."
                            : "El proveedor de IA está limitando peticiones ahora mismo.")
                        : (rateLimited.RetryAfter is { } retryAfter
                            ? $"The AI provider is rate-limited; retry after {retryAfter.TotalSeconds:0}s."
                            : "The AI provider is rate-limited."));

                case AnthropicResult.Unavailable unavailable:
                    CoachMetrics.Answers.Add(1, new KeyValuePair<string, object?>("outcome", "provider_unavailable"));
                    return new CoachAnswerResult.ProviderUnavailable(unavailable.Reason);

                default:
                    throw new InvalidOperationException($"Unhandled {nameof(AnthropicResult)} case: {llmResult.GetType().Name}.");
            }
        }

        // Unreachable — the loop above always returns by MaxAttempts.
        throw new InvalidOperationException("CoachService.AskAsync exited its attempt loop without returning.");
    }

    private async Task RecordInteractionAsync(
        Guid playerId, string question, string response, IReadOnlyList<Guid> citedIds, bool guardrailFallbackUsed, CancellationToken cancellationToken)
    {
        var interaction = new AiCoachInteraction
        {
            Id = Guid.NewGuid(),
            PlayerId = playerId,
            Question = question,
            Response = response,
            CitedInsightIds = citedIds,
            GuardrailFallbackUsed = guardrailFallbackUsed,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };

        await interactionRepository.AddAsync(interaction, cancellationToken);
    }

    private static string BuildUserMessage(string question, CoachContext context)
    {
        var sb = new StringBuilder();
        sb.Append("QUESTION: ").AppendLine(question);
        sb.AppendLine();
        sb.AppendLine("AVAILABLE CONTEXT:");
        sb.AppendLine();

        if (context.Profile is { } profile)
        {
            sb.AppendLine("Player profile summary (background only — not itself citable, has no id):");
            sb.AppendLine(FormattableString.Invariant(
                $"- winRate={profile.WinRate:0.00} averageKda={profile.AverageKda:0.00} averageCsPerMinute={profile.AverageCsPerMinute:0.00} averageGoldPerMinute={profile.AverageGoldPerMinute:0.00} averageXpPerMinute={profile.AverageXpPerMinute:0.00} aggressionScore={profile.AggressionScore:0.00} riskTolerance={profile.RiskTolerance:0.00}"));
            sb.AppendLine();
        }

        sb.AppendLine(context.Patterns.Count == 0 ? "Patterns: none." : "Patterns:");
        foreach (var pattern in context.Patterns)
        {
            sb.AppendLine(FormattableString.Invariant(
                $"- id={pattern.Id} taxonomyCode={pattern.TaxonomyCode} occurrences={pattern.Occurrences} gamesAffected={pattern.GamesAffected} gamesSampled={pattern.GamesSampled} trend={pattern.Trend} impact={pattern.Impact:0.00} confidence={(pattern.Confidence is { } patternConfidence ? patternConfidence.ToString("0.00", CultureInfo.InvariantCulture) : "unknown")} rootCause={Quote(pattern.RootCauseDescription)} preventionRule={Quote(pattern.PreventionRuleDescription)}"));
        }

        sb.AppendLine();
        sb.AppendLine(context.Strengths.Count == 0 ? "Strengths: none." : "Strengths (individual instances from recent matches):");
        foreach (var strength in context.Strengths)
        {
            sb.AppendLine(FormattableString.Invariant(
                $"- id={strength.Id} matchId={strength.MatchId} category={strength.Category} confidence={strength.Confidence:0.00}"));
        }

        sb.AppendLine();
        sb.AppendLine(context.TrainingGoals.Count == 0 ? "Training goals: none." : "Training goals:");
        foreach (var goal in context.TrainingGoals)
        {
            sb.AppendLine(FormattableString.Invariant(
                $"- id={goal.Id} description={Quote(goal.Description)} targetMetric={Quote(goal.TargetMetricDescription)} achieved={goal.IsAchieved} currentPatternTrend={goal.CurrentPatternTrend ?? "unknown"}"));
        }

        if (context.Match is { } match)
        {
            sb.AppendLine();
            sb.AppendLine(FormattableString.Invariant($"Match {match.MatchId} (win={match.Win}):"));
            sb.AppendLine(match.Decisions.Count == 0 ? "  Decisions: none." : "  Decisions:");
            foreach (var decision in match.Decisions)
            {
                sb.AppendLine(FormattableString.Invariant(
                    $"  - id={decision.Id} type={decision.Type} action={Quote(decision.ActionDescription)} quality={decision.QualityLevel} errors=[{string.Join(",", decision.ErrorTaxonomyCodes)}] strengths=[{string.Join(",", decision.StrengthCategories)}]"));
                if (decision.Knowledge is { } knowledge)
                {
                    AppendKnowledge(sb, knowledge);
                }
            }

            sb.AppendLine(match.Insights.Count == 0 ? "  Insights: none." : "  Insights:");
            foreach (var insight in match.Insights)
            {
                sb.AppendLine(FormattableString.Invariant($"  - id={insight.Id} summary={Quote(insight.Summary)} classification={insight.Classification}"));
            }
        }
        else if (question.Contains("match", StringComparison.OrdinalIgnoreCase))
        {
            sb.AppendLine();
            sb.AppendLine("No specific match context was supplied or resolved for this question.");
        }

        return sb.ToString();
    }

    /// <summary>
    /// What the player could know at the decision's timestamp (Spec §13). State Unknown means the player
    /// could not have known it; an unavailable snapshot means nothing was computed for that instant.
    /// </summary>
    private static void AppendKnowledge(StringBuilder sb, KnowledgeSnapshot knowledge)
    {
        if (!knowledge.IsAvailable)
        {
            sb.AppendLine(FormattableString.Invariant(
                $"    Player knowledge at {knowledge.TimestampMs}ms: unavailable (reason={knowledge.UnavailableReason})."));
            return;
        }

        sb.AppendLine(FormattableString.Invariant(
            $"    Player knowledge at {knowledge.TimestampMs}ms (what the player could know; state=Unknown means they could not know it):"));

        var rendered = new HashSet<Guid>();
        if (knowledge.EnemyJungler is { } jungler)
        {
            var id = jungler.ObservationId is { } junglerId ? junglerId.ToString() : "none (no enemy jungler identified; not citable)";
            sb.AppendLine(FormattableString.Invariant(
                $"    - id={id} subject={KnowledgeSubjects.EnemyJunglerPosition} state={jungler.State} source={jungler.Source?.ToString() ?? "null"} confidence={FormatConfidence(jungler.Confidence?.Value)} lastSeenTimestampMs={FormatNullable(jungler.LastSeenTimestampMs)} lastSeenRegion={jungler.LastSeenRegion ?? "null"} secondsSinceLastSeen={FormatNullable(jungler.SecondsSinceLastSeen)}"));
            if (jungler.ObservationId is { } citedJunglerId)
            {
                rendered.Add(citedJunglerId);
            }
        }

        foreach (var spell in knowledge.EnemySummonerSpells)
        {
            sb.AppendLine(FormattableString.Invariant(
                $"    - id={spell.ObservationId} subject={KnowledgeSubjects.EnemyJunglerSpell(spell.Spell)} spell={spell.Spell} state={spell.State} source={spell.Source} confidence={spell.Confidence.Value:0.00} secondsUntilReady={FormatNullable(spell.SecondsUntilReady)}"));
            rendered.Add(spell.ObservationId);
        }

        foreach (var observation in knowledge.Observations.Where(o => !rendered.Contains(o.Id)))
        {
            sb.AppendLine(FormattableString.Invariant(
                $"    - id={observation.Id} subject={observation.Subject} state={observation.State} source={observation.Source} confidence={observation.Confidence.Value:0.00}"));
        }
    }

    private static string FormatConfidence(decimal? value) =>
        value is { } v ? v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "null";

    private static string FormatNullable<T>(T? value)
        where T : struct, IFormattable =>
        value is { } v ? v.ToString(null, System.Globalization.CultureInfo.InvariantCulture) : "null";

    private static string Quote(string? value) => value is null ? "null" : $"\"{value.Replace("\"", "'", StringComparison.Ordinal)}\"";
}
