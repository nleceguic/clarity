using System.ComponentModel.DataAnnotations;

namespace Clarity.Contracts.Auth;

public sealed record RegisterRequest(
    [Required, MinLength(1), MaxLength(64)] string DisplayName,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(128)] string Password);

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record RefreshRequest([Required] string RefreshToken);

public sealed record LogoutRequest([Required] string RefreshToken);
