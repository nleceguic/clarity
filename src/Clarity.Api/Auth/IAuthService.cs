namespace Clarity.Api.Auth;

public interface IAuthService
{
    Task<AuthResult> RegisterAsync(string displayName, string email, string password, CancellationToken cancellationToken);
    Task<AuthResult> LoginAsync(string email, string password, CancellationToken cancellationToken);
    Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken);
}

public sealed record AuthResult(string AccessToken, string RefreshToken, DateTimeOffset AccessTokenExpiresAtUtc, Guid PlayerId, string DisplayName);

public sealed class EmailAlreadyRegisteredException(string email) : Exception($"Email '{email}' is already registered.");

public sealed class InvalidCredentialsException() : Exception("Invalid email or password.");

public sealed class InvalidRefreshTokenException() : Exception("Refresh token is invalid, expired, or already used.");
