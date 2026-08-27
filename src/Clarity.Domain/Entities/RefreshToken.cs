namespace Clarity.Domain.Entities;

/// <summary>Single-use — the auth service marks the presented token's <see cref="RevokedAtUtc"/> and issues a new one on every refresh (rotation), so a stolen but already-used token can't be replayed.</summary>
public sealed class RefreshToken
{
    public required Guid Id { get; init; }
    public required Guid PlayerId { get; init; }
    public required string Token { get; init; }
    public required DateTimeOffset ExpiresAtUtc { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
}
