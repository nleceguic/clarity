namespace Clarity.AiCoach.Anthropic;

/// <summary>
/// Configuration for the Anthropic Claude API call (Spec's technology decision table). The API key
/// is read from configuration the same way <c>RIOT_API_KEY</c> is — a flat, top-level key, not a
/// nested section — see <c>Program.cs</c> in Clarity.Api/Clarity.Worker for the exact read site.
/// </summary>
public sealed class AnthropicOptions
{
    public required string ApiKey { get; set; }

    /// <summary>
    /// Model id. Defaults to Claude Sonnet 5 — a deliberate MVP choice (strong reasoning/instruction-
    /// following for a guardrail-heavy task, without Opus-tier cost) flagged as an open question in
    /// this phase's completion report for you to confirm or override via configuration.
    /// </summary>
    public string Model { get; set; } = "claude-sonnet-5";

    public int MaxTokens { get; set; } = 1024;

    /// <summary>HTTP timeout for one Messages API call. The guardrail retry (Spec §19.2 step 3) makes up to two calls per question, so a 30s default caps a worst-case request around a minute.</summary>
    public int TimeoutSeconds { get; set; } = 30;

    public const string ApiVersion = "2023-06-01";

    public const string BaseUrl = "https://api.anthropic.com";
}
