using System.ComponentModel.DataAnnotations;

namespace Clarity.Contracts.Auth;

public sealed record RegisterRequest(
    [property: Required, MinLength(1), MaxLength(64)] string DisplayName,
    [property: Required, EmailAddress, MaxLength(256)] string Email,
    [property: Required, MinLength(8), MaxLength(128)] string Password);

public sealed record LoginRequest(
    [property: Required, EmailAddress] string Email,
    [property: Required] string Password);

public sealed record RefreshRequest([property: Required] string RefreshToken);

public sealed record LogoutRequest([property: Required] string RefreshToken);
