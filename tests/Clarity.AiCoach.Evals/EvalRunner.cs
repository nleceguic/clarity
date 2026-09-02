using Clarity.AiCoach.Anthropic;
using Clarity.AiCoach.Evals.Fakes;
using Microsoft.Extensions.Options;

namespace Clarity.AiCoach.Evals;

/// <summary>
/// Runs one <see cref="GoldenExample"/> through the real <see cref="CoachService"/> pipeline (real
/// context wiring shape, real <see cref="Guardrails.SystemPromptTemplates"/> prompt, real
/// <see cref="Guardrails.ClaimVerifier"/> verification and retry logic) and checks the result against
/// the example's must/must-not-contain assertions.
///
/// Two modes, chosen automatically per run:
/// - LIVE: <c>ANTHROPIC_API_KEY</c> is set in the environment — every example is sent to the real
///   Anthropic API, so a pass genuinely means "the model's real behavior satisfies the guardrails".
/// - OFFLINE: no key configured — <see cref="FixtureAnthropicClient"/> returns each example's own
///   hand-written <c>ExpectedGoodResponse</c> instead. A pass in this mode only proves the
///   verification/prompt PIPELINE correctly accepts a well-formed, correctly-cited answer; it does
///   NOT prove anything about a real model's actual behavior. The report always states which mode
///   produced each result.
/// </summary>
public static class EvalRunner
{
    public const string LiveMode = "LIVE";
    public const string OfflineMode = "OFFLINE (no ANTHROPIC_API_KEY configured — verification pipeline exercised against a fixture response, not a live model call)";

    public static async Task<IReadOnlyList<EvalResult>> RunAllAsync(CancellationToken cancellationToken = default)
    {
        var apiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
        var mode = string.IsNullOrWhiteSpace(apiKey) ? OfflineMode : LiveMode;

        var results = new List<EvalResult>();
        foreach (var example in GoldenDataset.Examples)
        {
            results.Add(await RunOneAsync(example, apiKey, mode, cancellationToken));
        }

        return results;
    }

    private static async Task<EvalResult> RunOneAsync(GoldenExample example, string? apiKey, string mode, CancellationToken cancellationToken)
    {
        IAnthropicClient anthropicClient = string.IsNullOrWhiteSpace(apiKey)
            ? new FixtureAnthropicClient(example.ExpectedGoodResponse)
            : BuildRealClient(apiKey);

        var coachService = new CoachService(
            new StubCoachContextBuilder(example.Context),
            anthropicClient,
            new NoOpAiCoachInteractionRepository());

        var playerId = Guid.NewGuid();
        var result = await coachService.AskAsync(playerId, example.Question, example.MatchId, "en", cancellationToken);

        return result switch
        {
            CoachAnswerResult.Answered answered => Evaluate(example, mode, answered),
            CoachAnswerResult.ProviderUnavailable unavailable => new EvalResult(
                example.Name, Passed: false, mode, Response: string.Empty, CitedIds: [], GuardrailFallbackUsed: false,
                FailureReasons: [$"AI provider unavailable: {unavailable.Reason}"]),
            _ => throw new InvalidOperationException("Unhandled CoachAnswerResult case."),
        };
    }

    private static EvalResult Evaluate(GoldenExample example, string mode, CoachAnswerResult.Answered answered)
    {
        var failures = new List<string>();

        foreach (var required in example.MustContain)
        {
            if (!answered.Response.Contains(required, StringComparison.OrdinalIgnoreCase))
            {
                failures.Add($"Missing required content: \"{required}\"");
            }
        }

        foreach (var forbidden in example.MustNotContain)
        {
            if (answered.Response.Contains(forbidden, StringComparison.OrdinalIgnoreCase))
            {
                failures.Add($"Contains forbidden content: \"{forbidden}\"");
            }
        }

        return new EvalResult(
            example.Name, Passed: failures.Count == 0, mode, answered.Response, answered.CitedIds,
            answered.GuardrailFallbackUsed, failures);
    }

    private static AnthropicClient BuildRealClient(string apiKey)
    {
        var options = new AnthropicOptions { ApiKey = apiKey };
        var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds) };
        return new AnthropicClient(new SingleHttpClientFactory(httpClient), Options.Create(options));
    }

    private sealed class SingleHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }
}
