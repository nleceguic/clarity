using System.Text.Json;

namespace Clarity.AiCoach.Anthropic;

/// <summary>
/// Anthropic's Messages API uses snake_case field names (e.g. "max_tokens", "stop_reason") — unlike
/// Riot's camelCase API (<c>RiotApiJsonOptions</c> uses <see cref="JsonNamingPolicy.CamelCase"/>), a
/// single naming policy can't derive snake_case from PascalCase C# property names, so every model
/// property here carries an explicit <c>[JsonPropertyName]</c> instead and this options instance
/// attaches no naming policy at all.
/// </summary>
public static class AnthropicJsonOptions
{
    public static readonly JsonSerializerOptions Default = new()
    {
        PropertyNameCaseInsensitive = true,
    };
}
