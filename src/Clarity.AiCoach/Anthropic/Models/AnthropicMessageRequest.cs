using System.Text.Json.Serialization;

namespace Clarity.AiCoach.Anthropic.Models;

/// <summary>Request body for POST /v1/messages. Field names are Anthropic's own (snake_case), not a naming policy — see <see cref="AnthropicJsonOptions"/>'s doc comment for why.</summary>
public sealed record AnthropicMessageRequest
{
    [JsonPropertyName("model")]
    public required string Model { get; init; }

    [JsonPropertyName("max_tokens")]
    public required int MaxTokens { get; init; }

    [JsonPropertyName("system")]
    public required string System { get; init; }

    [JsonPropertyName("messages")]
    public required IReadOnlyList<AnthropicMessage> Messages { get; init; }
}

public sealed record AnthropicMessage
{
    [JsonPropertyName("role")]
    public required string Role { get; init; }

    [JsonPropertyName("content")]
    public required string Content { get; init; }
}
