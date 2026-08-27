namespace Clarity.Api.Auth;

/// <summary>Bound from the <c>JwtSettings</c> config section for Issuer/Audience/expirations, but <see cref="Secret"/> is deliberately never read from that section — <c>Program.cs</c> sets it from the <c>JWT_SIGNING_KEY</c> environment variable only, so the signing key never appears in appsettings.json or source control.</summary>
public sealed class JwtSettings
{
    public const string SectionName = "JwtSettings";

    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = "Clarity";
    public string Audience { get; set; } = "ClarityClients";
    public int AccessTokenExpirationMinutes { get; set; } = 15;
    public int RefreshTokenExpirationDays { get; set; } = 7;
}
