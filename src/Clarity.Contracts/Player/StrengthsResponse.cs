namespace Clarity.Contracts.Player;

/// <summary>GET /api/v1/player/strengths — computed on demand (Spec §16's strength-pattern pipeline is never persisted, see the controller's doc comment), not read from a cached table.</summary>
public sealed record StrengthsResponse(
    bool IsAvailable,
    string? UnavailableReason,
    int? GamesSampled,
    int? MinimumRequired,
    IReadOnlyList<StrengthPatternResponse>? Strengths);

public sealed record StrengthPatternResponse(string Category, int Occurrences, int GamesAffected, int GamesSampled, string Trend, decimal Impact, decimal Confidence);
