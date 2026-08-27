using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;
using Microsoft.Extensions.Options;

namespace Clarity.Api.Auth;

public sealed class AuthService(
    IPlayerRepository playerRepository,
    IRefreshTokenRepository refreshTokenRepository,
    ITokenService tokenService,
    IOptions<JwtSettings> jwtOptions) : IAuthService
{
    private readonly JwtSettings _settings = jwtOptions.Value;

    public async Task<AuthResult> RegisterAsync(string displayName, string email, string password, CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await playerRepository.GetByEmailAsync(normalizedEmail, cancellationToken) is not null)
        {
            throw new EmailAlreadyRegisteredException(normalizedEmail);
        }

        var player = new Player
        {
            Id = Guid.CreateVersion7(),
            DisplayName = displayName,
            Email = normalizedEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };

        await playerRepository.AddAsync(player, cancellationToken);

        return await IssueTokensAsync(player, cancellationToken);
    }

    public async Task<AuthResult> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var player = await playerRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (player is null || !BCrypt.Net.BCrypt.Verify(password, player.PasswordHash))
        {
            throw new InvalidCredentialsException();
        }

        await refreshTokenRepository.RevokeAllForPlayerAsync(player.Id, cancellationToken);

        return await IssueTokensAsync(player, cancellationToken);
    }

    public async Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var stored = await refreshTokenRepository.GetByTokenAsync(refreshToken, cancellationToken);
        if (stored is null || stored.RevokedAtUtc is not null || stored.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            throw new InvalidRefreshTokenException();
        }

        await refreshTokenRepository.RevokeAsync(stored, cancellationToken);

        var player = await playerRepository.GetByIdAsync(stored.PlayerId, cancellationToken)
            ?? throw new InvalidRefreshTokenException();

        return await IssueTokensAsync(player, cancellationToken);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var stored = await refreshTokenRepository.GetByTokenAsync(refreshToken, cancellationToken);
        if (stored is not null && stored.RevokedAtUtc is null)
        {
            await refreshTokenRepository.RevokeAsync(stored, cancellationToken);
        }
    }

    private async Task<AuthResult> IssueTokensAsync(Player player, CancellationToken cancellationToken)
    {
        var accessToken = tokenService.GenerateAccessToken(player);
        var refreshTokenValue = tokenService.GenerateRefreshToken();
        var accessTokenExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(_settings.AccessTokenExpirationMinutes);

        var refreshToken = new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Token = refreshTokenValue,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            ExpiresAtUtc = DateTimeOffset.UtcNow.AddDays(_settings.RefreshTokenExpirationDays),
        };

        await refreshTokenRepository.AddAsync(refreshToken, cancellationToken);

        return new AuthResult(accessToken, refreshTokenValue, accessTokenExpiresAtUtc, player.Id, player.DisplayName);
    }
}
