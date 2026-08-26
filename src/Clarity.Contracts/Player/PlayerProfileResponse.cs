namespace Clarity.Contracts.Player;

/// <summary>
/// GET /api/v1/player/profile. <see cref="Aggression"/>/<see cref="RiskTolerance"/> are named without
/// a "Score"/"Probability" suffix deliberately — <c>PlayerProfile</c> has no per-field confidence for
/// them, and renaming avoids the confidence-pairing rule forcing a fabricated number onto a field
/// that has no real one. All fields are null when <see cref="IsAvailable"/> is false (no
/// <c>PlayerProfile</c> row yet for this player).
/// </summary>
public sealed record PlayerProfileResponse(
    bool IsAvailable,
    string? UnavailableReason,
    decimal? WinRate,
    decimal? AverageKda,
    decimal? AverageCsPerMinute,
    decimal? AverageGoldPerMinute,
    decimal? AverageXpPerMinute,
    decimal? Aggression,
    decimal? RiskTolerance,
    DateTimeOffset? LastUpdatedAtUtc);
