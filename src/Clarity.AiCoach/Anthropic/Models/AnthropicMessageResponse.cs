using System.Text.Json.Serialization;

namespace Clarity.AiCoach.Anthropic.Models;

public sealed record AnthropicMessageResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("content")]
    public IReadOnlyList<AnthropicContentBlock>? Content { get; init; }

    [JsonPropertyName("stop_reason")]
    public string? StopReason { get; init; }
}

public sealed record AnthropicContentBlock
{
    [JsonPropertyName("type")]
    public required string Type { get; init; }

    [JsonPropertyName("text")]
    public string? Text { get; init; }
}

/// <summary>Anthropic's error envelope, returned with a non-2xx status.</summary>
public sealed record AnthropicErrorResponse
{
    [JsonPropertyName("error")]
    public AnthropicErrorDetail? Error { get; init; }
}

public sealed record AnthropicErrorDetail
{
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }
}
