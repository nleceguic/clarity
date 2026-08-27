# Phase 18 — Security Hardening Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the placeholder `X-Player-Id` header auth used throughout Phases 5–17 with real JWT-based authentication/authorization (lightweight custom issuer, matching the developer's existing `D:\Portfolio\AuthCore` project conventions), and close the remaining security gaps in Master Plan §9 (per-user rate limiting, CORS, secrets handling, input validation).

**Architecture:** `Player` (already the ownership anchor for every resource in this codebase) gains `Email`/`PasswordHash` and becomes the login identity directly — no separate `User` table. A new `RefreshToken` entity tracks single-use, rotated refresh tokens. A lightweight `Clarity.Api/Auth/` layer (JwtSettings, TokenService, AuthService) issues/validates tokens; `AuthController` exposes register/login/refresh/logout. Every existing controller keeps its current ownership-scoping logic unchanged — only the *source* of the caller's player id moves from a header to `HttpContext.User`'s JWT claims, enforced by `[Authorize]` + ASP.NET Core's `JwtBearer` middleware. Per-player rate limiting uses the built-in `Microsoft.AspNetCore.RateLimiting` middleware (already in the shared framework, no new package), partitioned by the authenticated player's claim (falls back to IP for anonymous auth endpoints).

**Tech Stack:** ASP.NET Core 9 JwtBearer + `System.IdentityModel.Tokens.Jwt` (token issuance/validation), `BCrypt.Net-Next` (password hashing — matches `AuthCore`'s existing convention), EF Core/Npgsql (unchanged), built-in `Microsoft.AspNetCore.RateLimiting` middleware, built-in CORS middleware, Next.js client-side `localStorage` for bearer-token storage (no cookies → no CSRF exposure).

## Global Constraints

- Do not add ASP.NET Core Identity — a lightweight custom JWT issuer only (Master Plan §9.2, Phase 18 prompt step 1).
- Do not add a third-party auth-as-a-service dependency (Auth0, Clerk, etc.) (Phase 18 prompt constraint).
- Access tokens expire in 15 minutes; refresh tokens expire in 7 days, are single-use, and rotate on every refresh (Phase 18 prompt step 1, Master Plan §9.2).
- Password hashing via a well-established library, never hand-rolled crypto (Phase 18 prompt step 1) — `BCrypt.Net-Next`, matching `AuthCore`.
- Do not weaken any existing functional test to make auth integration easier — update placeholder-header tests to use real test-issued JWTs; never delete/skip them (Phase 18 prompt constraint).
- Zero remaining references to the `X-Player-Id` header in live source/tests/frontend code by the end of this plan (historical planning docs under `docs/superpowers/plans/*.md` and `clarity-master-implementation-plan.md` are execution history, not live code, and are intentionally left untouched — call this out explicitly in the final report).
- CORS must be restrictive (explicit origin allowlist, no wildcard) for the docker-compose configuration (Phase 18 prompt step 7).
- Bearer-token-in-`Authorization`-header is the chosen frontend storage pattern (not an httpOnly cookie) — CSRF protection is therefore correctly not needed; state this explicitly in the final report (Phase 18 prompt step 8, Master Plan §9.1).
- No secret (Riot API key, Anthropic API key, JWT signing key, DB connection string/password) may be hardcoded, logged, or returned in any API response (Phase 18 prompt step 5).

---

### Task 1: Domain + Persistence — Player auth fields, RefreshToken entity, migration

**Files:**
- Modify: `src/Clarity.Domain/Entities/Player.cs`
- Create: `src/Clarity.Domain/Entities/RefreshToken.cs`
- Modify: `src/Clarity.Persistence/Configurations/PlayerConfiguration.cs`
- Create: `src/Clarity.Persistence/Configurations/RefreshTokenConfiguration.cs`
- Modify: `src/Clarity.Persistence/ClarityDbContext.cs`
- Modify: `src/Clarity.Persistence/Repositories/PlayerRepository.cs`
- Create: `src/Clarity.Persistence/Repositories/RefreshTokenRepository.cs`
- Create (via `dotnet ef`): `src/Clarity.Persistence/Migrations/<timestamp>_AddPlayerAuthAndRefreshTokens.cs` (+ `.Designer.cs`, updated `ClarityDbContextModelSnapshot.cs`)

**Interfaces:**
- Produces: `Player.Email` (string, required), `Player.PasswordHash` (string, required), `Player.RefreshTokens` (`List<RefreshToken>`).
- Produces: `RefreshToken { Id, PlayerId, Token, ExpiresAtUtc, CreatedAtUtc, RevokedAtUtc }`.
- Produces: `IPlayerRepository.GetByEmailAsync(string email, CancellationToken)`.
- Produces: `IRefreshTokenRepository { AddAsync, GetByTokenAsync, RevokeAsync, RevokeAllForPlayerAsync }`.

- [ ] **Step 1: Update `Player`**

```csharp
namespace Clarity.Domain.Entities;

/// <summary>1—N <see cref="Account"/>; 1—1 <see cref="PlayerProfile"/>; 1—N <see cref="TrainingGoal"/>; 1—N <see cref="RefreshToken"/>. Also the login identity (Phase 18) — Email/PasswordHash live here rather than on a separate User table.</summary>
public sealed class Player
{
    public required Guid Id { get; init; }
    public required string DisplayName { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public List<Account> Accounts { get; init; } = [];
    public List<TrainingGoal> TrainingGoals { get; init; } = [];
    public List<RefreshToken> RefreshTokens { get; init; } = [];
    public PlayerProfile? Profile { get; set; }
}
```

- [ ] **Step 2: Create `RefreshToken`**

```csharp
namespace Clarity.Domain.Entities;

/// <summary>Single-use — <see cref="Api.Auth.AuthService"/> marks the presented token's <see cref="RevokedAtUtc"/> and issues a new one on every refresh (rotation), so a stolen but already-used token can't be replayed.</summary>
public sealed class RefreshToken
{
    public required Guid Id { get; init; }
    public required Guid PlayerId { get; init; }
    public required string Token { get; init; }
    public required DateTimeOffset ExpiresAtUtc { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
}
```

- [ ] **Step 3: Update `PlayerConfiguration`**

```csharp
using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class PlayerConfiguration : IEntityTypeConfiguration<Player>
{
    public void Configure(EntityTypeBuilder<Player> builder)
    {
        builder.ToTable("players", "ingestion");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.DisplayName).IsRequired();
        builder.Property(p => p.Email).IsRequired().HasMaxLength(256);
        builder.HasIndex(p => p.Email).IsUnique();
        builder.Property(p => p.PasswordHash).IsRequired();
        builder.Property(p => p.CreatedAtUtc).IsRequired();

        builder.HasMany(p => p.Accounts)
            .WithOne()
            .HasForeignKey(a => a.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(p => p.TrainingGoals)
            .WithOne()
            .HasForeignKey(g => g.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(p => p.RefreshTokens)
            .WithOne()
            .HasForeignKey(t => t.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(p => p.Profile)
            .WithOne()
            .HasForeignKey<PlayerProfile>(pp => pp.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
```

- [ ] **Step 4: Create `RefreshTokenConfiguration`**

```csharp
using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens", "ingestion");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.Token).IsRequired();
        builder.HasIndex(t => t.Token).IsUnique();
        builder.Property(t => t.ExpiresAtUtc).IsRequired();
        builder.Property(t => t.CreatedAtUtc).IsRequired();
    }
}
```

- [ ] **Step 5: Add the `DbSet` to `ClarityDbContext`**

Add `public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();` next to the other `DbSet<Player>` declaration.

- [ ] **Step 6: Extend `IPlayerRepository`**

```csharp
using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IPlayerRepository
{
    Task<Player?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Player?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task AddAsync(Player player, CancellationToken cancellationToken = default);
}

public sealed class PlayerRepository(ClarityDbContext dbContext) : IPlayerRepository
{
    public Task<Player?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Players.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<Player?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        dbContext.Players.SingleOrDefaultAsync(p => p.Email == email, cancellationToken);

    public async Task AddAsync(Player player, CancellationToken cancellationToken = default)
    {
        await dbContext.Players.AddAsync(player, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
```

- [ ] **Step 7: Create `RefreshTokenRepository`**

```csharp
using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IRefreshTokenRepository
{
    Task AddAsync(RefreshToken token, CancellationToken cancellationToken = default);
    Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken cancellationToken = default);
    Task RevokeAsync(RefreshToken token, CancellationToken cancellationToken = default);
    Task RevokeAllForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default);
}

public sealed class RefreshTokenRepository(ClarityDbContext dbContext) : IRefreshTokenRepository
{
    public async Task AddAsync(RefreshToken token, CancellationToken cancellationToken = default)
    {
        await dbContext.RefreshTokens.AddAsync(token, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken cancellationToken = default) =>
        dbContext.RefreshTokens.SingleOrDefaultAsync(t => t.Token == token, cancellationToken);

    public async Task RevokeAsync(RefreshToken token, CancellationToken cancellationToken = default)
    {
        token.RevokedAtUtc = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAllForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var activeTokens = await dbContext.RefreshTokens
            .Where(t => t.PlayerId == playerId && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.RevokedAtUtc = DateTimeOffset.UtcNow;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
```

- [ ] **Step 8: Generate the migration**

`Player` and every other domain entity constructed with `new Player { ... }` in tests will fail to compile until Task 6 adds `Email`/`PasswordHash` — that's expected; migration generation only needs the main solution (`src/`) to compile, not the test projects. Run:

```bash
dotnet ef migrations add AddPlayerAuthAndRefreshTokens --project src/Clarity.Persistence
```

Verify the generated migration adds `email` (unique, not null), `password_hash` (not null) to `ingestion.players`, and a new `ingestion.refresh_tokens` table with a unique index on `token`.

- [ ] **Step 9: Commit**

```bash
git add src/Clarity.Domain/Entities/Player.cs src/Clarity.Domain/Entities/RefreshToken.cs src/Clarity.Persistence/Configurations/PlayerConfiguration.cs src/Clarity.Persistence/Configurations/RefreshTokenConfiguration.cs src/Clarity.Persistence/ClarityDbContext.cs src/Clarity.Persistence/Repositories/PlayerRepository.cs src/Clarity.Persistence/Repositories/RefreshTokenRepository.cs src/Clarity.Persistence/Migrations/
git commit -m "feat(persistence): add Player auth fields and RefreshToken entity"
```

---

### Task 2: JWT issuer + AuthService + Contracts DTOs

**Files:**
- Modify: `src/Clarity.Api/Clarity.Api.csproj`
- Create: `src/Clarity.Api/Auth/JwtSettings.cs`
- Create: `src/Clarity.Api/Auth/ITokenService.cs`
- Create: `src/Clarity.Api/Auth/TokenService.cs`
- Create: `src/Clarity.Api/Auth/IAuthService.cs`
- Create: `src/Clarity.Api/Auth/AuthService.cs`
- Create: `src/Clarity.Contracts/Auth/AuthRequests.cs`
- Create: `src/Clarity.Contracts/Auth/AuthResponses.cs`

**Interfaces:**
- Consumes: `IPlayerRepository`, `IRefreshTokenRepository` (Task 1).
- Produces: `ITokenService.GenerateAccessToken(Player)`, `ITokenService.GenerateRefreshToken()`.
- Produces: `IAuthService.RegisterAsync/LoginAsync/RefreshAsync/LogoutAsync` returning `AuthResult(string AccessToken, string RefreshToken, DateTimeOffset AccessTokenExpiresAtUtc, Guid PlayerId, string DisplayName)`; throws `EmailAlreadyRegisteredException`, `InvalidCredentialsException`, `InvalidRefreshTokenException`.
- Produces (Task 3 consumes): `Clarity.Contracts.Auth.RegisterRequest/LoginRequest/RefreshRequest/LogoutRequest/AuthResponse`.

- [ ] **Step 1: Add package references**

```xml
<PackageReference Include="BCrypt.Net-Next" Version="4.0.3" />
<PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="9.0.19" />
<PackageReference Include="System.IdentityModel.Tokens.Jwt" Version="8.*" />
```

Add these three lines to the existing `<ItemGroup>` in `src/Clarity.Api/Clarity.Api.csproj` alongside `Microsoft.EntityFrameworkCore.Design`/`Swashbuckle.AspNetCore`. `BCrypt.Net-Next` matches the developer's existing `AuthCore.Infrastructure.csproj` convention for password hashing; the two JWT packages mirror `AuthCore.API.csproj`/`AuthCore.Infrastructure.csproj`, pinned at `9.0.19` to match this repo's own `net9.0` pinning style for Microsoft ASP.NET Core packages (see `Microsoft.EntityFrameworkCore.Design` in the same file) rather than `AuthCore`'s floating `10.0.*` (this repo targets net9, `AuthCore` targets net10).

- [ ] **Step 2: Run `dotnet restore`**

```bash
dotnet restore src/Clarity.Api/Clarity.Api.csproj
```

Expected: restores successfully, no version conflicts.

- [ ] **Step 3: Create `JwtSettings`**

```csharp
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
```

- [ ] **Step 4: Create `ITokenService`**

```csharp
using Clarity.Domain.Entities;

namespace Clarity.Api.Auth;

public interface ITokenService
{
    string GenerateAccessToken(Player player);
    string GenerateRefreshToken();
}
```

- [ ] **Step 5: Create `TokenService`**

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Clarity.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Clarity.Api.Auth;

public sealed class TokenService : ITokenService
{
    private readonly SymmetricSecurityKey _key;
    private readonly JwtSettings _settings;

    public TokenService(IOptions<JwtSettings> options)
    {
        _settings = options.Value;
        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Secret));
    }

    public string GenerateAccessToken(Player player)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, player.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, player.Email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_settings.AccessTokenExpirationMinutes),
            signingCredentials: new SigningCredentials(_key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var bytes = new byte[64];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes);
    }
}
```

Note this deliberately has no `ValidateToken`/`GetUserIdFromToken` method (unlike `AuthCore.Infrastructure.Services.TokenService`) — access-token validation is delegated entirely to the `JwtBearer` middleware (Task 3), and the refresh flow looks up the refresh token by its own DB row rather than decoding an access token, which is simpler and doesn't require validating an already-expired access token.

- [ ] **Step 6: Create `IAuthService`**

```csharp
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
```

- [ ] **Step 7: Create `AuthService`**

```csharp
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
```

- [ ] **Step 8: Create Contracts DTOs**

`src/Clarity.Contracts/Auth/AuthRequests.cs`:

```csharp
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
```

`src/Clarity.Contracts/Auth/AuthResponses.cs`:

```csharp
namespace Clarity.Contracts.Auth;

public sealed record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    Guid PlayerId,
    string DisplayName);
```

- [ ] **Step 9: Build**

```bash
dotnet build src/Clarity.Api/Clarity.Api.csproj
```

Expected: fails only on the pre-existing `Player` seed sites that don't yet set `Email`/`PasswordHash` (test projects — fixed in Task 6) — `Clarity.Api` itself and its other project references should build cleanly since nothing here is consumed yet.

- [ ] **Step 10: Commit**

```bash
git add src/Clarity.Api/Clarity.Api.csproj src/Clarity.Api/Auth/ src/Clarity.Contracts/Auth/
git commit -m "feat(api): add lightweight JWT issuer and AuthService"
```

---

### Task 3: AuthController, Program.cs wiring, config, secrets plumbing

**Files:**
- Create: `src/Clarity.Api/Controllers/AuthController.cs`
- Modify: `src/Clarity.Api/Program.cs`
- Modify: `src/Clarity.Api/appsettings.json`
- Modify: `infrastructure/docker-compose.yml`
- Modify: `infrastructure/.env.example`

**Interfaces:**
- Consumes: `IAuthService` (Task 2), `Clarity.Contracts.Auth.*` (Task 2).
- Produces: `POST /api/v1/auth/register`, `POST /api/v1/auth/login`, `POST /api/v1/auth/refresh`, `POST /api/v1/auth/logout` — all `[AllowAnonymous]`.
- Produces: `JwtSettings` registered as `IOptions<JwtSettings>` with `Secret` sourced only from `JWT_SIGNING_KEY`; CORS policy `"Frontend"`; a global per-player rate limiter.

- [ ] **Step 1: Create `AuthController`**

```csharp
using Clarity.Api.Auth;
using Clarity.Contracts.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

/// <summary>Phase 18 — the only controller that does not inherit <see cref="ClarityControllerBase"/> (it must be reachable without a token in the first place).</summary>
[ApiController]
[Route("api/v1/auth")]
[AllowAnonymous]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await authService.RegisterAsync(request.DisplayName, request.Email, request.Password, cancellationToken);
            return Created(string.Empty, ToResponse(result));
        }
        catch (EmailAlreadyRegisteredException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await authService.LoginAsync(request.Email, request.Password, cancellationToken);
            return Ok(ToResponse(result));
        }
        catch (InvalidCredentialsException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await authService.RefreshAsync(request.RefreshToken, cancellationToken);
            return Ok(ToResponse(result));
        }
        catch (InvalidRefreshTokenException ex)
        {
            return Unauthorized(new { message = ex.Message });
        }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(request.RefreshToken, cancellationToken);
        return NoContent();
    }

    private static AuthResponse ToResponse(AuthResult result) =>
        new(result.AccessToken, result.RefreshToken, result.AccessTokenExpiresAtUtc, result.PlayerId, result.DisplayName);
}
```

Note: none of these `catch` blocks put the exception object anywhere near the response beyond the fixed, developer-authored `.Message` on each custom exception type (never a raw password, hash, or token) — safe per the Task 5 secrets audit.

- [ ] **Step 2: Update `appsettings.json`**

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "RiotApi": {
    "PlatformRegion": "euw1",
    "ContinentalRegion": "europe"
  },
  "JwtSettings": {
    "Issuer": "Clarity",
    "Audience": "ClarityClients",
    "AccessTokenExpirationMinutes": 15,
    "RefreshTokenExpirationDays": 7
  },
  "Cors": {
    "AllowedOrigins": ["http://localhost:3000"]
  },
  "RateLimiting": {
    "PermitLimit": 100,
    "WindowSeconds": 60
  }
}
```

`JwtSettings:Secret` is deliberately absent — it is only ever read from the `JWT_SIGNING_KEY` environment variable (Step 4), so it can never end up committed in `appsettings.json`.

- [ ] **Step 3: Update `Program.cs` usings**

Add to the top of `src/Clarity.Api/Program.cs`:

```csharp
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Clarity.Api.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
```

- [ ] **Step 4: Wire authentication/authorization, CORS, and rate limiting**

Insert after the existing `builder.Services.AddControllers();` line and before the Swagger block:

```csharp
var jwtSecret = builder.Configuration["JWT_SIGNING_KEY"]
    ?? throw new InvalidOperationException("JWT_SIGNING_KEY is not configured.");
var jwtSettingsSection = builder.Configuration.GetSection(JwtSettings.SectionName);
var jwtIssuer = jwtSettingsSection["Issuer"] ?? "Clarity";
var jwtAudience = jwtSettingsSection["Audience"] ?? "ClarityClients";

builder.Services.Configure<JwtSettings>(options =>
{
    options.Secret = jwtSecret;
    options.Issuer = jwtIssuer;
    options.Audience = jwtAudience;
    options.AccessTokenExpirationMinutes = jwtSettingsSection.GetValue("AccessTokenExpirationMinutes", 15);
    options.RefreshTokenExpirationDays = jwtSettingsSection.GetValue("RefreshTokenExpirationDays", 7);
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
        };
    });

builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000"];

builder.Services.AddCors(options =>
{
    // No AllowCredentials(): the frontend sends the JWT in the Authorization header, not a
    // cookie, so the browser never needs to send credentials cross-origin for this to work.
    options.AddPolicy("Frontend", policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var rateLimitPermitLimit = builder.Configuration.GetValue("RateLimiting:PermitLimit", 100);
var rateLimitWindowSeconds = builder.Configuration.GetValue("RateLimiting:WindowSeconds", 60);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Partitioned by authenticated player id where available (every ClarityControllerBase
    // endpoint), falling back to remote IP for the anonymous /api/v1/auth/* endpoints — distinct
    // from and in addition to Clarity.Ingestion.RateLimiting's outbound, Riot-API-facing limiter.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var partitionKey = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } playerId
            ? $"player:{playerId}"
            : $"ip:{httpContext.Connection.RemoteIpAddress}";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = rateLimitPermitLimit,
            Window = TimeSpan.FromSeconds(rateLimitWindowSeconds),
            QueueLimit = 0,
        });
    });
});

builder.Services.AddScoped<IPlayerRepository, PlayerRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
```

- [ ] **Step 5: Update the request pipeline**

Replace:

```csharp
app.UseHttpsRedirection();

app.UseAuthorization();
```

with:

```csharp
app.UseHttpsRedirection();

app.UseCors("Frontend");
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
```

(`UseCors` before `UseAuthentication`/`UseAuthorization` per ASP.NET Core's required ordering; `UseRateLimiter` after `UseAuthentication` so the limiter's partition key can read `HttpContext.User`.)

- [ ] **Step 6: Update `infrastructure/docker-compose.yml`**

The `api` service is currently missing `ANTHROPIC_API_KEY` entirely (a pre-existing gap — `Program.cs` has required it since Phase 15, so `docker-compose up` for `api` would already fail at startup without it; fixed here as part of the secrets audit). Replace the `api` service's `environment:` block with:

```yaml
    environment:
      ConnectionStrings__Default: "Host=postgres;Port=5432;Database=${POSTGRES_DB:-clarity};Username=${POSTGRES_USER:-clarity};Password=${POSTGRES_PASSWORD:-changeme}"
      Redis__ConnectionString: "redis:6379"
      RIOT_API_KEY: "${RIOT_API_KEY:-RGAPI-00000000-0000-0000-0000-000000000000}"
      ANTHROPIC_API_KEY: "${ANTHROPIC_API_KEY:-sk-ant-00000000000000000000000000000000000000000000}"
      JWT_SIGNING_KEY: "${JWT_SIGNING_KEY:-CHANGE_ME_INSECURE_DEV_ONLY_SIGNING_KEY_1234567890}"
      Cors__AllowedOrigins__0: "${FRONTEND_ORIGIN:-http://localhost:3000}"
```

And the `worker` service's `environment:` block (also missing `ANTHROPIC_API_KEY`):

```yaml
    environment:
      ConnectionStrings__Default: "Host=postgres;Port=5432;Database=${POSTGRES_DB:-clarity};Username=${POSTGRES_USER:-clarity};Password=${POSTGRES_PASSWORD:-changeme}"
      Redis__ConnectionString: "redis:6379"
      RIOT_API_KEY: "${RIOT_API_KEY:-RGAPI-00000000-0000-0000-0000-000000000000}"
      ANTHROPIC_API_KEY: "${ANTHROPIC_API_KEY:-sk-ant-00000000000000000000000000000000000000000000}"
```

- [ ] **Step 7: Update `infrastructure/.env.example`**

Append:

```
# Anthropic API key for the AI Coach (Clarity.AiCoach). Get one at https://console.anthropic.com/
ANTHROPIC_API_KEY=sk-ant-00000000000000000000000000000000000000000000

# JWT signing key (Phase 18, Spec §22). Generate a real one for any non-local deployment, e.g.:
#   openssl rand -base64 48
# The insecure default below is fine for local dev only — never use it anywhere reachable.
JWT_SIGNING_KEY=CHANGE_ME_INSECURE_DEV_ONLY_SIGNING_KEY_1234567890

# Origin the frontend is served from — the only origin the API's CORS policy allows.
FRONTEND_ORIGIN=http://localhost:3000
```

- [ ] **Step 8: Build**

```bash
dotnet build src/Clarity.Api/Clarity.Api.csproj
```

Expected: succeeds (Task 2 already fixed the DTO/service layer; this task only adds the controller and composition-root wiring, neither of which any test project depends on directly).

- [ ] **Step 9: Commit**

```bash
git add src/Clarity.Api/Controllers/AuthController.cs src/Clarity.Api/Program.cs src/Clarity.Api/appsettings.json infrastructure/docker-compose.yml infrastructure/.env.example
git commit -m "feat(api): wire JWT auth, CORS, and per-player rate limiting into Program.cs"
```

---

### Task 4: Replace placeholder auth in every controller

**Files:**
- Modify: `src/Clarity.Api/Controllers/ClarityControllerBase.cs`
- Modify: `src/Clarity.Api/Controllers/AccountsController.cs`
- Modify: `src/Clarity.Api/Controllers/PlayerController.cs`
- Modify: `src/Clarity.Api/Controllers/TrainingController.cs`
- Modify: `src/Clarity.Api/Controllers/ChampionsController.cs`
- Modify: `src/Clarity.Api/Controllers/CoachController.cs`
- Modify: `src/Clarity.Api/Controllers/AnalysisController.cs`
- Modify: `src/Clarity.Api/Controllers/DuoController.cs`
- Modify: `src/Clarity.Api/Controllers/MatchesController.cs`

**Interfaces:**
- Produces: `ClarityControllerBase` is now `[Authorize]`; `TryGetCallerPlayerId(out Guid)` reads `ClaimTypes.NameIdentifier` from `User` instead of the `X-Player-Id` header; `Unauthenticated()` replaces `UnauthorizedPlaceholder()` (same 401 response shape, new name — every call site below is updated).

- [ ] **Step 1: Rewrite `ClarityControllerBase`**

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

/// <summary>
/// Shared auth (Phase 18) every resource-scoped controller inherits: <see cref="AuthorizeAttribute"/>
/// rejects unauthenticated real HTTP requests before the action runs, and
/// <see cref="TryGetCallerPlayerId"/> reads the caller's id from the validated JWT's `sub` claim
/// (mapped to <see cref="ClaimTypes.NameIdentifier"/> by the default JWT inbound claim mapping) —
/// never from a client-supplied header. The manual check stays alongside <see cref="AuthorizeAttribute"/>
/// because most of this project's controller tests invoke actions directly against a real Postgres,
/// bypassing the ASP.NET Core authorization middleware entirely (see the Phase 5 plan's "Design
/// decision" note) — those tests set <c>HttpContext.User</c> directly and rely on this method.
/// </summary>
[Authorize]
public abstract class ClarityControllerBase : ControllerBase
{
    protected bool TryGetCallerPlayerId(out Guid playerId)
    {
        var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (claimValue is not null && Guid.TryParse(claimValue, out playerId))
        {
            return true;
        }

        playerId = Guid.Empty;
        return false;
    }

    protected IActionResult Unauthenticated() =>
        Unauthorized(new { message = "A valid access token is required." });
}
```

- [ ] **Step 2: Rename call sites — mechanical, one per occurrence**

In each of the following files, replace every `return UnauthorizedPlaceholder();` with `return Unauthenticated();` (the guard `if (!TryGetCallerPlayerId(out var playerId)) { ... }` above it is unchanged — `TryGetCallerPlayerId` already reads from claims now via Step 1):

- `PlayerController.cs` (4 occurrences)
- `TrainingController.cs` (2 occurrences)
- `ChampionsController.cs` (1 occurrence)
- `CoachController.cs` (1 occurrence)
- `AnalysisController.cs` (2 occurrences)
- `DuoController.cs` (1 occurrence)
- `MatchesController.cs` (5 occurrences)

- [ ] **Step 3: Fix `AccountsController`**

`Ingest` already uses the shared helper — only rename its call site (`UnauthorizedPlaceholder()` → `Unauthenticated()`) per Step 2. `Link` has its own inline duplicate of the old header check; replace it:

```csharp
    [HttpPost("link")]
    public async Task<IActionResult> Link([FromBody] LinkAccountRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        if (string.IsNullOrWhiteSpace(request.GameName) ||
```

(removing the old `if (!Request.Headers.TryGetValue("X-Player-Id", out var header) || !Guid.TryParse(header, out var playerId)) { return Unauthorized(...); }` block and its doc comment above it — everything from `.Link`'s body onward that already referenced `playerId` is unchanged, since the variable name is the same).

- [ ] **Step 4: Build**

```bash
dotnet build src/Clarity.Api/Clarity.Api.csproj
```

Expected: succeeds with zero references to `UnauthorizedPlaceholder` or `X-Player-Id` remaining under `src/`.

```bash
grep -rn "X-Player-Id\|UnauthorizedPlaceholder" src/
```

Expected: no output.

- [ ] **Step 5: Commit**

```bash
git add src/Clarity.Api/Controllers/
git commit -m "feat(api): replace placeholder X-Player-Id auth with JWT claims across every controller"
```

---

### Task 5: Secrets-safe exception middleware

**Files:**
- Modify: `src/Clarity.Api/Middleware/ExceptionHandlingMiddleware.cs`

**Interfaces:**
- Produces: `Map(Exception)` now returns `(int StatusCode, string Title, TimeSpan? RetryAfter, string Detail)` — the fourth element is `exception.Message` for every named/expected exception type (unchanged, already-safe developer-authored messages) but a fixed generic string for the unmatched fallback case, since an unclassified exception (e.g. an Npgsql connection failure) can embed the DB connection string/password in `.Message`.

- [ ] **Step 1: Update `Map` and its caller**

```csharp
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            var (statusCode, title, retryAfter, detail) = Map(exception);
            logger.LogError(exception, "Request failed with an unhandled exception, mapped to HTTP {StatusCode}.", statusCode);

            if (retryAfter is { } value)
            {
                context.Response.Headers.RetryAfter = ((int)value.TotalSeconds).ToString();
            }

            context.Response.ContentType = "application/problem+json";
            context.Response.StatusCode = statusCode;

            var problemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Type = $"https://httpstatuses.com/{statusCode}",
            };

            await context.Response.WriteAsJsonAsync(problemDetails);
        }
    }

    /// <summary>Internal (not private) so <c>ExceptionHandlingMiddlewareTests</c> can verify every mapping directly, without needing a live HTTP pipeline.</summary>
    internal static (int StatusCode, string Title, TimeSpan? RetryAfter, string Detail) Map(Exception exception) => exception switch
    {
        AccountNotFoundException => (StatusCodes.Status404NotFound, "Account not found", null, exception.Message),
        AccountAlreadyLinkedException => (StatusCodes.Status409Conflict, "Account already linked to a different player", null, exception.Message),
        UnsupportedRegionException => (StatusCodes.Status400BadRequest, "Unsupported region", null, exception.Message),
        RiotApiRateLimitedException riotRateLimited => (StatusCodes.Status503ServiceUnavailable, "The Riot API is rate-limited", riotRateLimited.RetryAfter, exception.Message),
        RiotApiUnexpectedResponseException => (StatusCodes.Status502BadGateway, "The Riot API returned an unexpected response", null, exception.Message),
        RiotApiUnexpectedStatusException => (StatusCodes.Status502BadGateway, "The Riot API returned an unexpected response", null, exception.Message),
        MatchIngestionException => (StatusCodes.Status502BadGateway, "Match ingestion failed", null, exception.Message),
        RateLimiterQueueFullException => (StatusCodes.Status503ServiceUnavailable, "Too many requests are already queued for the upstream rate limiter", null, exception.Message),
        // Deliberately NOT exception.Message here — an unclassified exception (e.g. an Npgsql
        // connection failure) can embed the DB connection string/password; every *expected*
        // exception type above already carries a safe, developer-authored message instead.
        _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred", null, "An unexpected error occurred. Contact support if this persists."),
    };
}
```

- [ ] **Step 2: Run the existing middleware tests**

```bash
dotnet test tests/Clarity.Api.IntegrationTests --filter "FullyQualifiedName~ExceptionHandlingMiddlewareTests"
```

Expected: all pass unchanged (they assert on status codes only, not `Detail`).

- [ ] **Step 3: Commit**

```bash
git add src/Clarity.Api/Middleware/ExceptionHandlingMiddleware.cs
git commit -m "fix(api): never surface a raw unclassified exception message (secrets audit)"
```

---

### Task 6: Update existing tests to real JWT claims (no behavior change)

**Files:**
- Create: `tests/Clarity.Api.IntegrationTests/TestAuthentication.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/Controllers/MatchesControllerTests.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/Controllers/PlayerControllerTests.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/Controllers/TrainingControllerTests.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/Controllers/ChampionsControllerTests.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/Controllers/AccountsControllerTests.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/Controllers/CoachControllerTests.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/Controllers/DuoControllerTests.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/Controllers/AnalysisControllerTests.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/Services/PlayerAnalysisRunnerTests.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/MatchIngestion/MatchIngestionJobIntegrationTests.cs`

**Interfaces:**
- Produces: `TestAuthentication.SetCallerPlayerId(HttpContext httpContext, Guid playerId)` and `TestAuthentication.ClearCallerPlayerId(HttpContext httpContext)` — every `BuildController` helper below uses these instead of setting the `X-Player-Id` header.

- [ ] **Step 1: Create the shared test helper**

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Clarity.Api.IntegrationTests;

/// <summary>
/// Every controller test in this project builds its controller by direct instantiation rather than
/// through a real HTTP request (see the Phase 5 plan's "Design decision" note), so the real
/// JwtBearer middleware never runs. This mirrors exactly what that middleware would have populated
/// on <c>HttpContext.User</c> from a valid token's `sub` claim, so
/// <see cref="Clarity.Api.Controllers.ClarityControllerBase.TryGetCallerPlayerId"/> behaves
/// identically to a real authenticated request.
/// </summary>
public static class TestAuthentication
{
    public static void SetCallerPlayerId(HttpContext httpContext, Guid playerId)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, playerId.ToString())], "TestAuth");
        httpContext.User = new ClaimsPrincipal(identity);
    }

    public static void ClearCallerPlayerId(HttpContext httpContext)
    {
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
    }
}
```

- [ ] **Step 2: Update `MatchesControllerTests.BuildController`**

Replace `controller.Request.Headers["X-Player-Id"] = callerPlayerId.ToString();` with `TestAuthentication.SetCallerPlayerId(controller.HttpContext, callerPlayerId);`. Add `using Clarity.Api.IntegrationTests;` if the namespace isn't already in scope (it is — same namespace `Clarity.Api.IntegrationTests.Controllers` is nested under it, so no new `using` is actually required; reference `TestAuthentication` unqualified).

Then in `GetMatches_MissingPlayerIdHeader_ReturnsUnauthorized`, replace:

```csharp
var controller = BuildController(dbContext, Guid.CreateVersion7());
controller.Request.Headers.Remove("X-Player-Id");
```

with:

```csharp
var controller = BuildController(dbContext, Guid.CreateVersion7());
TestAuthentication.ClearCallerPlayerId(controller.HttpContext);
```

(the test name can stay as-is — it documents *behavior*, "no caller identity", which is still accurate; renaming it is optional polish, not required.)

Also update `SeedOwnedMatchAsync`'s `new Player { Id = ..., DisplayName = "Matches Test Player", CreatedAtUtc = ... }` to add `Email = "matches-test@test.clarity.dev", PasswordHash = "test-hash",`.

- [ ] **Step 3: Apply the identical two edits to the remaining controller test files**

For each of `PlayerControllerTests.cs`, `TrainingControllerTests.cs`, `ChampionsControllerTests.cs`, `AccountsControllerTests.cs`:
1. In `BuildController`, replace `controller.Request.Headers["X-Player-Id"] = callerPlayerId.ToString();` with `TestAuthentication.SetCallerPlayerId(controller.HttpContext, callerPlayerId);`.
2. In every `new Player { Id = ..., DisplayName = "...", CreatedAtUtc = ... }` seed site, add `Email = "<unique-per-file>@test.clarity.dev", PasswordHash = "test-hash",` (use a distinct local-part per file/seed helper so the new unique index on `Email` never collides across tests in the same shared Postgres container — e.g. `player-controller-test@test.clarity.dev`, `training-test@test.clarity.dev`, `champions-test@test.clarity.dev`, `integration-test@test.clarity.dev`, and for `AccountsControllerTests.CreatePlayerAsync` (called multiple times per test) interpolate a fresh GUID: `Email = $"accounts-test-{Guid.NewGuid()}@test.clarity.dev"`).

For `AccountsControllerTests.cs` specifically, `Link_MissingPlayerIdHeader_ReturnsUnauthorized` and `Ingest_MissingPlayerIdHeader_ReturnsUnauthorized` build the controller inline (not via `BuildController`) — leave their controller construction alone but replace the header-removal/no-header-set logic: since these tests build a fresh `DefaultHttpContext()` and never set a header today, the equivalent "no caller identity" state under claims-based auth is simply *not calling* `TestAuthentication.SetCallerPlayerId` at all (a fresh `ClaimsPrincipal` on `DefaultHttpContext()` already has no claims) — no code change needed in `Link_MissingPlayerIdHeader_ReturnsUnauthorized`; for `Ingest_MissingPlayerIdHeader_ReturnsUnauthorized`, replace `var controller = BuildController(RiotSuccessResponder, dbContext, Guid.CreateVersion7()); controller.Request.Headers.Remove("X-Player-Id");` with `var controller = BuildController(RiotSuccessResponder, dbContext, Guid.CreateVersion7()); TestAuthentication.ClearCallerPlayerId(controller.HttpContext);`.

- [ ] **Step 4: Apply the equivalent edits to the nullable-`callerPlayerId` files**

For `CoachControllerTests.cs`, `DuoControllerTests.cs`, `AnalysisControllerTests.cs`, `BuildController` takes `Guid? callerPlayerId` and conditionally sets the header:

```csharp
if (callerPlayerId is { } id)
{
    controller.Request.Headers["X-Player-Id"] = id.ToString();
}
```

Replace with:

```csharp
if (callerPlayerId is { } id)
{
    TestAuthentication.SetCallerPlayerId(controller.HttpContext, id);
}
```

(when `callerPlayerId` is `null`, the controller's `HttpContext.User` is left as `DefaultHttpContext()`'s default empty principal — already "no caller identity", no `else` branch needed.)

- [ ] **Step 5: Fix the two non-controller test files that seed `Player` directly**

In `tests/Clarity.Api.IntegrationTests/Services/PlayerAnalysisRunnerTests.cs`, both `new Player { Id = playerId, DisplayName = "Analysis Runner Test Player", CreatedAtUtc = ... }` and `"...Test Player 2"` need `Email`/`PasswordHash` added (e.g. `Email = "analysis-runner-test-1@test.clarity.dev"` / `"...-2@test.clarity.dev"`, `PasswordHash = "test-hash"`).

In `tests/Clarity.Api.IntegrationTests/MatchIngestion/MatchIngestionJobIntegrationTests.cs`, the `new Player { Id = Guid.CreateVersion7(), DisplayName = "Ingestion Test Player", CreatedAtUtc = ... }` site needs the same two properties added (`Email = "ingestion-test@test.clarity.dev"`, `PasswordHash = "test-hash"`).

- [ ] **Step 6: Build and run the full integration test project**

```bash
dotnet build tests/Clarity.Api.IntegrationTests
dotnet test tests/Clarity.Api.IntegrationTests
```

Expected: builds cleanly with zero `X-Player-Id` references; every previously-passing test (including every `*MissingPlayerIdHeader*` 401 test and every ownership-forbidden test) still passes, now driven by claims instead of a header.

```bash
grep -rn "X-Player-Id" tests/
```

Expected: no output.

- [ ] **Step 7: Commit**

```bash
git add tests/Clarity.Api.IntegrationTests/
git commit -m "test: drive existing controller tests off JWT claims instead of X-Player-Id"
```

---

### Task 7: Real end-to-end auth flow tests (register/login/refresh/expiry/invalid)

**Files:**
- Modify: `tests/Clarity.Api.IntegrationTests/PostgresFixture.cs`
- Modify: `tests/Clarity.Api.IntegrationTests/OpenApi/OpenApiSnapshotTests.cs`
- Create: `tests/Clarity.Api.IntegrationTests/Auth/ClarityWebAppFactory.cs`
- Create: `tests/Clarity.Api.IntegrationTests/Auth/AuthFlowTests.cs`

**Interfaces:**
- Consumes: `PostgresFixture` (existing, extended with a `ConnectionString` property), `PostgresCollection` (existing).
- Produces: `ClarityWebAppFactory(string connectionString)` — a real, in-process ASP.NET Core host (unlike every other test in this project) with `[Authorize]`, JwtBearer validation, and rate limiting all genuinely active; `ClarityWebAppFactory.TestJwtSigningKey` (a fixed, >=32-byte test-only signing key) exposed so tests can hand-craft tokens (e.g. an already-expired one) that the real middleware will still recognize as correctly signed.

- [ ] **Step 1: Expose the connection string from `PostgresFixture`**

Add to `PostgresFixture`:

```csharp
    public string ConnectionString =>
        _container?.GetConnectionString() ?? throw new InvalidOperationException($"{nameof(PostgresFixture)} has not been initialized.");
```

- [ ] **Step 2: Put `OpenApiSnapshotTests` in the shared Postgres collection**

`ClarityWebAppFactory` (Step 4) sets several process-wide environment variables — the same mechanism `ClarityApiFactory` already uses and documents ("`Program.cs` reads ... inline via top-level statements before `WebApplicationFactory`'s `ConfigureWebHost` config-override hook has a chance to run"). Environment variables are process-global, so two `WebApplicationFactory`-based test classes mutating them concurrently (xunit runs different collections in parallel by default) could race. `OpenApiSnapshotTests` currently has no `[Collection]` attribute, so it's the only other `WebApplicationFactory`-based test and the only thing that could race with the new tests below. Add:

```csharp
[Collection(PostgresCollection.Name)]
public sealed class OpenApiSnapshotTests(ClarityApiFactory factory) : IClassFixture<ClarityApiFactory>
```

(`IClassFixture<ClarityApiFactory>` is unrelated to and compatible with `[Collection]` — this class still gets its own `ClarityApiFactory` instance, it just now also participates in `PostgresCollection`'s guaranteed-sequential execution alongside every other Postgres-touching test, including the new ones in this task, eliminating the race.)

- [ ] **Step 3: Run the OpenApi test to confirm the collection change alone doesn't break anything**

```bash
dotnet test tests/Clarity.Api.IntegrationTests --filter "FullyQualifiedName~OpenApiSnapshotTests"
```

Expected: passes, same as before.

- [ ] **Step 4: Create `ClarityWebAppFactory`**

```csharp
using Microsoft.AspNetCore.Mvc.Testing;

namespace Clarity.Api.IntegrationTests.Auth;

/// <summary>
/// Boots the real ASP.NET Core host (unlike every other test in this project, which instantiates
/// controllers directly — see the Phase 5 plan's "Design decision" note) against a real, already-
/// migrated Postgres container, so [Authorize]/JwtBearer validation/per-player rate limiting — none
/// of which run for a directly-instantiated controller — are genuinely exercised end-to-end.
/// Sets its config as process environment variables in the constructor (not <c>ConfigureWebHost</c>)
/// for the same documented reason <see cref="OpenApi.ClarityApiFactory"/> does: <c>Program.cs</c>
/// reads this configuration inline, before <c>WebApplicationFactory</c>'s config-override hook can
/// run. Every test using this factory must belong to <see cref="PostgresCollection"/> so these
/// process-wide environment variable writes never race another <c>WebApplicationFactory</c> instance.
/// </summary>
public sealed class ClarityWebAppFactory : WebApplicationFactory<Program>
{
    /// <summary>Fixed so tests can hand-sign their own tokens (e.g. an already-expired one) that the real middleware still validates as correctly signed. &gt;=32 bytes, satisfying HS256's minimum key size.</summary>
    public const string TestJwtSigningKey = "integration-test-signing-key-please-do-not-use-in-real-deployments";

    public ClarityWebAppFactory(string connectionString)
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", connectionString);
        Environment.SetEnvironmentVariable("RIOT_API_KEY", "integration-test-riot-key");
        Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", "integration-test-anthropic-key");
        Environment.SetEnvironmentVariable("JWT_SIGNING_KEY", TestJwtSigningKey);
    }
}
```

- [ ] **Step 5: Create `AuthFlowTests`**

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Clarity.Contracts.Auth;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Clarity.Api.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public sealed class AuthFlowTests(PostgresFixture fixture)
{
    private static string UniqueEmail() => $"auth-flow-{Guid.NewGuid()}@test.clarity.dev";

    private HttpClient CreateClient() => new ClarityWebAppFactory(fixture.ConnectionString).CreateClient();

    [Fact]
    public async Task Register_ThenLogin_ThenAccessProtectedResource_Succeeds()
    {
        using var client = CreateClient();
        var email = UniqueEmail();

        var registerResponse = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Auth Flow Player", email, "correct-horse-battery-staple"));
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(email, "correct-horse-battery-staple"));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        var protectedResponse = await client.GetAsync("/api/v1/matches");
        Assert.Equal(HttpStatusCode.OK, protectedResponse.StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        using var client = CreateClient();
        var email = UniqueEmail();

        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("First", email, "correct-horse-battery-staple"));
        var secondResponse = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Second", email, "another-password-1"));

        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsUnauthorized()
    {
        using var client = CreateClient();
        var email = UniqueEmail();
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Player", email, "correct-horse-battery-staple"));

        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "wrong-password"));

        Assert.Equal(HttpStatusCode.Unauthorized, loginResponse.StatusCode);
    }

    [Fact]
    public async Task ProtectedResource_NoToken_ReturnsUnauthorized()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/api/v1/matches");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedResource_MalformedToken_ReturnsUnauthorized()
    {
        using var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-jwt");

        var response = await client.GetAsync("/api/v1/matches");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedResource_ExpiredToken_ReturnsUnauthorized()
    {
        using var client = CreateClient();
        var expiredToken = SignToken(Guid.NewGuid(), expires: DateTime.UtcNow.AddMinutes(-1));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expiredToken);

        var response = await client.GetAsync("/api/v1/matches");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_RotatesToken_OldRefreshTokenCannotBeReused()
    {
        using var client = CreateClient();
        var email = UniqueEmail();
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Player", email, "correct-horse-battery-staple"));
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "correct-horse-battery-staple"));
        var original = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();

        var firstRefreshResponse = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(original!.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, firstRefreshResponse.StatusCode);
        var rotated = await firstRefreshResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotEqual(original.RefreshToken, rotated!.RefreshToken);

        var newAccessResponse = await client.SendAsync(AuthenticatedGet("/api/v1/matches", rotated.AccessToken));
        Assert.Equal(HttpStatusCode.OK, newAccessResponse.StatusCode);

        var reuseResponse = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(original.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResponse.StatusCode);
    }

    [Fact]
    public async Task Refresh_UnknownToken_ReturnsUnauthorized()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest("not-a-real-refresh-token"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_ThenRefresh_ReturnsUnauthorized()
    {
        using var client = CreateClient();
        var email = UniqueEmail();
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Player", email, "correct-horse-battery-staple"));
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "correct-horse-battery-staple"));
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();

        var logoutResponse = await client.PostAsJsonAsync("/api/v1/auth/logout", new LogoutRequest(auth!.RefreshToken));
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        var refreshResponse = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(auth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }

    private static HttpRequestMessage AuthenticatedGet(string path, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    /// <summary>Hand-signs a token with the same key/issuer/audience <see cref="ClarityWebAppFactory"/> configures the real host with, so the real JwtBearer middleware validates its signature but rejects it purely on <paramref name="expires"/>.</summary>
    private static string SignToken(Guid playerId, DateTime expires)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ClarityWebAppFactory.TestJwtSigningKey));
        var token = new JwtSecurityToken(
            issuer: "Clarity",
            audience: "ClarityClients",
            claims: [new Claim(JwtRegisteredClaimNames.Sub, playerId.ToString())],
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
```

- [ ] **Step 6: Add the `Microsoft.AspNetCore.Mvc.Testing`-adjacent JSON helper package if missing**

`System.Net.Http.Json`'s `PostAsJsonAsync`/`ReadFromJsonAsync` ship in the shared framework for net9 — no new package needed. Confirm with:

```bash
dotnet build tests/Clarity.Api.IntegrationTests
```

Expected: builds cleanly.

- [ ] **Step 7: Run the new tests**

```bash
dotnet test tests/Clarity.Api.IntegrationTests --filter "FullyQualifiedName~AuthFlowTests"
```

Expected: all pass.

- [ ] **Step 8: Commit**

```bash
git add tests/Clarity.Api.IntegrationTests/PostgresFixture.cs tests/Clarity.Api.IntegrationTests/OpenApi/OpenApiSnapshotTests.cs tests/Clarity.Api.IntegrationTests/Auth/
git commit -m "test(api): end-to-end auth flow tests through the real JWT pipeline"
```

---

### Task 8: Cross-player ownership + rate-limiting HTTP tests

**Files:**
- Create: `tests/Clarity.Api.IntegrationTests/Auth/CrossPlayerOwnershipTests.cs`
- Create: `tests/Clarity.Api.IntegrationTests/Auth/RateLimitingTests.cs`

**Interfaces:**
- Consumes: `ClarityWebAppFactory`, `PostgresFixture` (Task 7).

- [ ] **Step 1: Create `CrossPlayerOwnershipTests`**

This is the most important test file in this phase (Phase 18 prompt, Testing section) — it proves that a *real, validly-signed JWT for Player B* cannot reach Player A's data, end-to-end through `[Authorize]` and the real claims pipeline (the per-controller-direct-instantiation tests in Task 6 already prove the ownership *logic*; this proves the *plumbing* delivering the claim is correct).

```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Clarity.Contracts.Accounts;
using Clarity.Contracts.Auth;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Xunit;

namespace Clarity.Api.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public sealed class CrossPlayerOwnershipTests(PostgresFixture fixture)
{
    private HttpClient CreateClient() => new ClarityWebAppFactory(fixture.ConnectionString).CreateClient();

    private static async Task<AuthResponse> RegisterAndLoginAsync(HttpClient client, string label)
    {
        var email = $"ownership-{label}-{Guid.NewGuid()}@test.clarity.dev";
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(label, email, "correct-horse-battery-staple"));
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "correct-horse-battery-staple"));
        return (await loginResponse.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private static void AuthorizeAs(HttpClient client, AuthResponse auth) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

    private async Task<(Account Account, Match Match)> SeedOwnedMatchAsync(Guid playerId)
    {
        await using var dbContext = fixture.CreateDbContext();
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = playerId,
            Puuid = Guid.CreateVersion7().ToString(),
            RiotGameName = "Ownership Test",
            RiotTagLine = "EUW",
            Region = "euw1",
            IsVerified = true,
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        };
        var match = new Match
        {
            Id = Guid.CreateVersion7(),
            RiotMatchId = $"EUW1_{Guid.CreateVersion7()}",
            GameVersion = "15.16.1",
            QueueId = 420,
            GameStartUtc = DateTimeOffset.UtcNow,
            DurationSeconds = 1800,
        };
        var participant = new Participant
        {
            Id = Guid.CreateVersion7(),
            MatchId = match.Id,
            AccountId = account.Id,
            Puuid = account.Puuid,
            ChampionId = 64,
            TeamId = 100,
            Role = Role.Jungle,
            Win = true,
        };

        dbContext.Accounts.Add(account);
        dbContext.Matches.Add(match);
        dbContext.Participants.Add(participant);
        await dbContext.SaveChangesAsync();

        return (account, match);
    }

    [Fact]
    public async Task PlayerB_WithAValidToken_CannotReadPlayerAsMatch()
    {
        using var client = CreateClient();
        var playerA = await RegisterAndLoginAsync(client, "PlayerA");
        var playerB = await RegisterAndLoginAsync(client, "PlayerB");
        var (_, match) = await SeedOwnedMatchAsync(playerA.PlayerId);

        AuthorizeAs(client, playerB);
        var response = await client.GetAsync($"/api/v1/matches/{match.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PlayerB_WithAValidToken_DoesNotSeePlayerAsMatchInTheirOwnList()
    {
        using var client = CreateClient();
        var playerA = await RegisterAndLoginAsync(client, "PlayerA");
        var playerB = await RegisterAndLoginAsync(client, "PlayerB");
        await SeedOwnedMatchAsync(playerA.PlayerId);

        AuthorizeAs(client, playerB);
        var response = await client.GetAsync("/api/v1/matches");

        response.EnsureSuccessStatusCode();
        var matches = await response.Content.ReadFromJsonAsync<List<Clarity.Contracts.Matches.MatchSummaryResponse>>();
        Assert.Empty(matches!);
    }

    [Fact]
    public async Task PlayerB_WithAValidToken_CannotIngestPlayerAsAccount()
    {
        using var client = CreateClient();
        var playerA = await RegisterAndLoginAsync(client, "PlayerA");
        var playerB = await RegisterAndLoginAsync(client, "PlayerB");
        var (account, _) = await SeedOwnedMatchAsync(playerA.PlayerId);

        AuthorizeAs(client, playerB);
        var response = await client.PostAsync($"/api/v1/accounts/{account.Id}/ingest", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
```

- [ ] **Step 2: Create `RateLimitingTests`**

```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Clarity.Contracts.Auth;
using Xunit;

namespace Clarity.Api.IntegrationTests.Auth;

[Collection(PostgresCollection.Name)]
public sealed class RateLimitingTests(PostgresFixture fixture)
{
    /// <summary>Matches the default <c>RateLimiting:PermitLimit</c> in appsettings.json — exceeding it (rather than overriding it to a smaller test-only value) avoids mutating the same process-wide config a concurrent <see cref="ClarityWebAppFactory"/>-based test could be relying on.</summary>
    private const int DefaultPermitLimit = 100;

    [Fact]
    public async Task ExceedingThePerPlayerLimit_Returns429()
    {
        using var client = new ClarityWebAppFactory(fixture.ConnectionString).CreateClient();
        var email = $"rate-limit-{Guid.NewGuid()}@test.clarity.dev";
        await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Rate Limit Player", email, "correct-horse-battery-staple"));
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "correct-horse-battery-staple"));
        var auth = (await loginResponse.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        HttpStatusCode? lastStatus = null;
        for (var i = 0; i < DefaultPermitLimit + 1; i++)
        {
            var response = await client.GetAsync("/api/v1/matches");
            lastStatus = response.StatusCode;
            if (lastStatus == HttpStatusCode.TooManyRequests)
            {
                break;
            }
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, lastStatus);
    }
}
```

- [ ] **Step 3: Run the new tests**

```bash
dotnet test tests/Clarity.Api.IntegrationTests --filter "FullyQualifiedName~CrossPlayerOwnershipTests|FullyQualifiedName~RateLimitingTests"
```

Expected: all pass. If `RateLimitingTests` is flaky/slow in CI, that's a signal `DefaultPermitLimit` is too high for a fast in-process test loop, not a signal to change production defaults — lower `RateLimiting:PermitLimit` in `appsettings.json`/`docker-compose.yml`/`.env.example` together (Task 3) if so, keeping the test's constant in sync.

- [ ] **Step 4: Commit**

```bash
git add tests/Clarity.Api.IntegrationTests/Auth/CrossPlayerOwnershipTests.cs tests/Clarity.Api.IntegrationTests/Auth/RateLimitingTests.cs
git commit -m "test(api): cross-player ownership and per-player rate-limiting HTTP tests"
```

---

### Task 9: Secrets-audit test

**Files:**
- Create: `tests/Clarity.Api.IntegrationTests/Auth/SecretsAuditTests.cs`

**Interfaces:**
- Consumes: `ClarityWebAppFactory` (Task 7), a custom in-memory `ILoggerProvider`.

- [ ] **Step 1: Create a capturing logger provider and the audit test**

```csharp
using System.Collections.Concurrent;
using System.Net.Http.Json;
using Clarity.Contracts.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Clarity.Api.IntegrationTests.Auth;

/// <summary>
/// Phase 18 secrets audit: exercises register/login/refresh/logout plus a deliberate error path,
/// then asserts none of the four known secret values ever appear in a captured log message or in
/// any HTTP response body. Scoped to this one factory's request lifecycle rather than the whole
/// test-suite process — instrumenting every test class's logging pipeline for one audit assertion
/// would be much larger, more fragile surface area for the same guarantee this already gives:
/// <see cref="ExceptionHandlingMiddleware"/> (Task 5) is the only place a caught exception's message
/// reaches a response, and every log call in this codebase logs structured exception objects/fixed
/// message templates, never a raw secret value — this test proves both for a real, running host.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class SecretsAuditTests(PostgresFixture fixture)
{
    private static readonly string[] KnownSecrets =
    [
        ClarityWebAppFactory.TestJwtSigningKey,
        "integration-test-riot-key",
        "integration-test-anthropic-key",
    ];

    [Fact]
    public async Task NoKnownSecretAppearsInLogsOrResponses_AcrossAFullAuthLifecycleAndAnErrorPath()
    {
        var capturingLoggerProvider = new CapturingLoggerProvider();
        await using var factory = new ClarityWebAppFactory(fixture.ConnectionString).WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(capturingLoggerProvider)));
        using var client = factory.CreateClient();

        var email = $"secrets-audit-{Guid.NewGuid()}@test.clarity.dev";
        var registerResponse = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest("Secrets Audit Player", email, "correct-horse-battery-staple"));
        var registerBody = await registerResponse.Content.ReadAsStringAsync();

        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "correct-horse-battery-staple"));
        var loginBody = await loginResponse.Content.ReadAsStringAsync();
        var auth = (await JsonSerializerHelper.Deserialize<AuthResponse>(loginBody))!;

        var refreshResponse = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(auth.RefreshToken));
        var refreshBody = await refreshResponse.Content.ReadAsStringAsync();

        // Deliberate error path: an unaccepted account id for a nonexistent account trips the
        // generic exception-handling branch Task 5 sanitized.
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var notFoundResponse = await client.PostAsync($"/api/v1/accounts/{Guid.NewGuid()}/ingest", content: null);
        var notFoundBody = await notFoundResponse.Content.ReadAsStringAsync();

        var allResponseBodies = new[] { registerBody, loginBody, refreshBody, notFoundBody };
        var allLogMessages = capturingLoggerProvider.CapturedMessages;

        foreach (var secret in KnownSecrets)
        {
            Assert.DoesNotContain(allResponseBodies, body => body.Contains(secret, StringComparison.Ordinal));
            Assert.DoesNotContain(allLogMessages, message => message.Contains(secret, StringComparison.Ordinal));
        }
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentBag<string> CapturedMessages { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(CapturedMessages);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(ConcurrentBag<string> sink) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                sink.Add(formatter(state, exception));
                if (exception is not null)
                {
                    sink.Add(exception.ToString());
                }
            }
        }
    }
}
```

Note: `JsonSerializerHelper.Deserialize<T>` above is just `System.Text.Json.JsonSerializer.Deserialize<T>` — replace that placeholder call with `System.Text.Json.JsonSerializer.Deserialize<AuthResponse>(loginBody)` directly (add `using System.Text.Json;`) rather than inventing a helper class.

- [ ] **Step 2: Run it**

```bash
dotnet test tests/Clarity.Api.IntegrationTests --filter "FullyQualifiedName~SecretsAuditTests"
```

Expected: passes. If it fails, it means either a response body or a log line actually contains the raw JWT signing key/Riot key/Anthropic key — treat that as a real finding to fix (most likely culprit: a log statement or `ProblemDetails.Detail` that wasn't caught by Task 5's sanitization), not a test to loosen.

- [ ] **Step 3: Commit**

```bash
git add tests/Clarity.Api.IntegrationTests/Auth/SecretsAuditTests.cs
git commit -m "test(api): secrets-audit test — no known secret in logs or responses across a full auth lifecycle"
```

---

### Task 10: Frontend — token storage, auth-aware `apiFetch`

**Files:**
- Create: `frontend/lib/auth.ts`
- Modify: `frontend/lib/api-client.ts`
- Modify: `frontend/lib/api-client.test.ts`
- Create: `frontend/lib/auth.test.ts`
- Delete: `frontend/lib/dev-player.ts`

**Interfaces:**
- Produces: `getAccessToken()`, `getRefreshToken()`, `setTokens(access, refresh)`, `clearTokens()`, `register(displayName, email, password)`, `login(email, password)`, `refreshAccessToken()` (returns the new access token or `null`), `logout()`.
- Produces: `apiFetch` now attaches `Authorization: Bearer <token>`, retries once through `refreshAccessToken()` on a 401, and redirects to `/login` if that retry also fails.

- [ ] **Step 1: Create `frontend/lib/auth.ts`**

```typescript
export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAtUtc: string;
  playerId: string;
  displayName: string;
}

const ACCESS_TOKEN_KEY = "clarity.accessToken";
const REFRESH_TOKEN_KEY = "clarity.refreshToken";

export function getAccessToken(): string | null {
  if (typeof window === "undefined") return null;
  return window.localStorage.getItem(ACCESS_TOKEN_KEY);
}

export function getRefreshToken(): string | null {
  if (typeof window === "undefined") return null;
  return window.localStorage.getItem(REFRESH_TOKEN_KEY);
}

export function setTokens(accessToken: string, refreshToken: string): void {
  window.localStorage.setItem(ACCESS_TOKEN_KEY, accessToken);
  window.localStorage.setItem(REFRESH_TOKEN_KEY, refreshToken);
}

export function clearTokens(): void {
  window.localStorage.removeItem(ACCESS_TOKEN_KEY);
  window.localStorage.removeItem(REFRESH_TOKEN_KEY);
}

async function postJson<T>(path: string, body: unknown): Promise<T> {
  const response = await fetch(path, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
  if (!response.ok) {
    throw new Error(`${path} failed with ${response.status}`);
  }
  return (await response.json()) as T;
}

export async function register(displayName: string, email: string, password: string): Promise<AuthResponse> {
  const result = await postJson<AuthResponse>("/api/v1/auth/register", { displayName, email, password });
  setTokens(result.accessToken, result.refreshToken);
  return result;
}

export async function login(email: string, password: string): Promise<AuthResponse> {
  const result = await postJson<AuthResponse>("/api/v1/auth/login", { email, password });
  setTokens(result.accessToken, result.refreshToken);
  return result;
}

/** Returns the new access token, or null if the refresh token is missing/invalid — callers must then send the user to /login. */
export async function refreshAccessToken(): Promise<string | null> {
  const refreshToken = getRefreshToken();
  if (!refreshToken) return null;

  try {
    const result = await postJson<AuthResponse>("/api/v1/auth/refresh", { refreshToken });
    setTokens(result.accessToken, result.refreshToken);
    return result.accessToken;
  } catch {
    clearTokens();
    return null;
  }
}

export async function logout(): Promise<void> {
  const refreshToken = getRefreshToken();
  clearTokens();
  if (refreshToken) {
    await fetch("/api/v1/auth/logout", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ refreshToken }),
    }).catch(() => {});
  }
}
```

- [ ] **Step 2: Update `frontend/lib/api-client.ts`**

Replace the top of the file (the `DEV_PLAYER_ID` import/re-export) and the `apiFetch` implementation:

```typescript
import { getAccessToken, refreshAccessToken, clearTokens } from "@/lib/auth";
```

(remove `import { DEV_PLAYER_ID } from "@/lib/dev-player"; export { DEV_PLAYER_ID };`)

Replace the existing `apiFetch` function with:

```typescript
async function doFetch(path: string, init: RequestInit | undefined, accessToken: string | null): Promise<Response> {
  return fetch(path, {
    ...init,
    headers: {
      ...(accessToken ? { Authorization: `Bearer ${accessToken}` } : {}),
      ...(init?.body ? { "Content-Type": "application/json" } : {}),
      ...init?.headers,
    },
  });
}

export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  let accessToken = getAccessToken();
  let response = await doFetch(path, init, accessToken);

  if (response.status === 401) {
    accessToken = await refreshAccessToken();
    if (accessToken) {
      response = await doFetch(path, init, accessToken);
    }
  }

  if (!response.ok) {
    if (response.status === 401) {
      clearTokens();
      if (typeof window !== "undefined") {
        window.location.assign("/login");
      }
    }
    throw new ApiError(response.status, `${init?.method ?? "GET"} ${path} failed with ${response.status}`);
  }

  return (await response.json()) as T;
}
```

(the `ApiError` class and the `api` object below it are unchanged.)

- [ ] **Step 3: Delete `frontend/lib/dev-player.ts`**

- [ ] **Step 4: Rewrite `frontend/lib/api-client.test.ts`**

```typescript
import { describe, expect, it, vi, beforeEach } from "vitest";
import { apiFetch, ApiError } from "@/lib/api-client";
import * as auth from "@/lib/auth";

vi.mock("@/lib/auth", () => ({
  getAccessToken: vi.fn(),
  refreshAccessToken: vi.fn(),
  clearTokens: vi.fn(),
}));

describe("apiFetch", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
    vi.mocked(auth.getAccessToken).mockReturnValue("access-token-1");
  });

  it("attaches the Authorization header and returns parsed JSON", async () => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response(JSON.stringify({ ok: true }), { status: 200 }));

    const result = await apiFetch<{ ok: boolean }>("/api/v1/player/profile");

    expect(result).toEqual({ ok: true });
    const [, init] = vi.mocked(fetch).mock.calls[0];
    expect((init?.headers as Record<string, string>).Authorization).toBe("Bearer access-token-1");
  });

  it("refreshes and retries once on a 401, then succeeds with the new token", async () => {
    vi.mocked(fetch)
      .mockResolvedValueOnce(new Response("", { status: 401 }))
      .mockResolvedValueOnce(new Response(JSON.stringify({ ok: true }), { status: 200 }));
    vi.mocked(auth.refreshAccessToken).mockResolvedValueOnce("access-token-2");

    const result = await apiFetch<{ ok: boolean }>("/api/v1/player/profile");

    expect(result).toEqual({ ok: true });
    expect(fetch).toHaveBeenCalledTimes(2);
    const [, secondInit] = vi.mocked(fetch).mock.calls[1];
    expect((secondInit?.headers as Record<string, string>).Authorization).toBe("Bearer access-token-2");
  });

  it("throws ApiError and clears tokens when the refresh also fails", async () => {
    vi.mocked(fetch).mockResolvedValue(new Response("", { status: 401 }));
    vi.mocked(auth.refreshAccessToken).mockResolvedValueOnce(null);

    await expect(apiFetch("/api/v1/matches")).rejects.toMatchObject(
      new ApiError(401, "GET /api/v1/matches failed with 401"),
    );
    expect(auth.clearTokens).toHaveBeenCalled();
  });

  it("throws ApiError with the status code on a non-2xx, non-401 response", async () => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response("", { status: 404 }));

    await expect(apiFetch("/api/v1/matches/does-not-exist")).rejects.toMatchObject(
      new ApiError(404, "GET /api/v1/matches/does-not-exist failed with 404"),
    );
  });
});
```

- [ ] **Step 5: Create `frontend/lib/auth.test.ts`**

```typescript
import { describe, expect, it, vi, beforeEach, afterEach } from "vitest";
import { getAccessToken, getRefreshToken, setTokens, clearTokens, login, refreshAccessToken } from "@/lib/auth";

describe("token storage", () => {
  afterEach(() => window.localStorage.clear());

  it("round-trips access/refresh tokens through localStorage", () => {
    setTokens("access-1", "refresh-1");

    expect(getAccessToken()).toBe("access-1");
    expect(getRefreshToken()).toBe("refresh-1");

    clearTokens();

    expect(getAccessToken()).toBeNull();
    expect(getRefreshToken()).toBeNull();
  });
});

describe("login", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
    window.localStorage.clear();
  });

  it("posts credentials and persists the returned tokens", async () => {
    const body = {
      accessToken: "access-1",
      refreshToken: "refresh-1",
      accessTokenExpiresAtUtc: "2026-08-27T00:15:00Z",
      playerId: "11111111-1111-1111-1111-111111111111",
      displayName: "Test Player",
    };
    vi.mocked(fetch).mockResolvedValueOnce(new Response(JSON.stringify(body), { status: 200 }));

    const result = await login("player@test.clarity.dev", "correct-horse-battery-staple");

    expect(result).toEqual(body);
    expect(getAccessToken()).toBe("access-1");
    const [path, init] = vi.mocked(fetch).mock.calls[0];
    expect(path).toBe("/api/v1/auth/login");
    expect(JSON.parse(init!.body as string)).toEqual({ email: "player@test.clarity.dev", password: "correct-horse-battery-staple" });
  });
});

describe("refreshAccessToken", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
    window.localStorage.clear();
  });

  it("returns null and clears tokens when there is no refresh token stored", async () => {
    const result = await refreshAccessToken();

    expect(result).toBeNull();
    expect(fetch).not.toHaveBeenCalled();
  });

  it("clears tokens and returns null when the server rejects the refresh token", async () => {
    setTokens("stale-access", "stale-refresh");
    vi.mocked(fetch).mockResolvedValueOnce(new Response("", { status: 401 }));

    const result = await refreshAccessToken();

    expect(result).toBeNull();
    expect(getAccessToken()).toBeNull();
  });
});
```

- [ ] **Step 6: Run the frontend test suite**

```bash
cd frontend && npm test
```

Expected: all pass.

- [ ] **Step 7: Commit**

```bash
git add frontend/lib/auth.ts frontend/lib/api-client.ts frontend/lib/api-client.test.ts frontend/lib/auth.test.ts
git rm frontend/lib/dev-player.ts
git commit -m "feat(frontend): real JWT token storage and auth-aware apiFetch"
```

---

### Task 11: Frontend — login page, route guard, layout wiring

**Files:**
- Create: `frontend/app/login/page.tsx`
- Create: `frontend/components/layout/AuthGuard.tsx`
- Modify: `frontend/app/layout.tsx`
- Delete: `frontend/components/layout/DevPlayerBanner.tsx`

**Interfaces:**
- Consumes: `login`, `register`, `logout`, `getAccessToken` (Task 10).

- [ ] **Step 1: Create the login page**

```tsx
"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { login, register } from "@/lib/auth";

export default function LoginPage() {
  const router = useRouter();
  const [mode, setMode] = useState<"login" | "register">("login");
  const [displayName, setDisplayName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      if (mode === "login") {
        await login(email, password);
      } else {
        await register(displayName, email, password);
      }
      router.push("/dashboard");
    } catch {
      setError(mode === "login" ? "Invalid email or password." : "Could not register — that email may already be in use.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div className="mx-auto max-w-sm space-y-6">
      <h1 className="text-xl font-semibold text-navy">{mode === "login" ? "Log in" : "Create your account"}</h1>
      <form onSubmit={handleSubmit} className="space-y-4">
        {mode === "register" && (
          <label className="block text-sm">
            Display name
            <input
              className="mt-1 w-full rounded border border-primary-blue/20 px-3 py-2"
              value={displayName}
              onChange={(event) => setDisplayName(event.target.value)}
              required
            />
          </label>
        )}
        <label className="block text-sm">
          Email
          <input
            type="email"
            className="mt-1 w-full rounded border border-primary-blue/20 px-3 py-2"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            required
          />
        </label>
        <label className="block text-sm">
          Password
          <input
            type="password"
            minLength={8}
            className="mt-1 w-full rounded border border-primary-blue/20 px-3 py-2"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            required
          />
        </label>
        {error && <p className="text-sm text-severity-high">{error}</p>}
        <button
          type="submit"
          disabled={submitting}
          className="w-full rounded bg-navy px-4 py-2 text-sm font-medium text-white disabled:opacity-50"
        >
          {mode === "login" ? "Log in" : "Create account"}
        </button>
      </form>
      <button
        type="button"
        className="text-sm text-primary-blue underline"
        onClick={() => setMode(mode === "login" ? "register" : "login")}
      >
        {mode === "login" ? "Need an account? Register" : "Already have an account? Log in"}
      </button>
    </div>
  );
}
```

- [ ] **Step 2: Create `AuthGuard`**

```tsx
"use client";

import { useEffect, useState } from "react";
import { usePathname, useRouter } from "next/navigation";
import { getAccessToken, logout } from "@/lib/auth";

const PUBLIC_PATHS = ["/login"];

export function AuthGuard({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const [ready, setReady] = useState(false);

  useEffect(() => {
    setReady(false);
    if (PUBLIC_PATHS.includes(pathname)) {
      setReady(true);
      return;
    }
    if (!getAccessToken()) {
      router.replace("/login");
      return;
    }
    setReady(true);
  }, [pathname, router]);

  if (!ready) return null;

  const isPublicPath = PUBLIC_PATHS.includes(pathname);

  return (
    <>
      {!isPublicPath && (
        <div className="flex items-center justify-end bg-accent-blue/10 px-6 py-2 text-xs text-primary-blue">
          <button
            type="button"
            onClick={() => {
              void logout();
              router.replace("/login");
            }}
            className="underline"
          >
            Log out
          </button>
        </div>
      )}
      {children}
    </>
  );
}
```

- [ ] **Step 3: Update `frontend/app/layout.tsx`**

```tsx
import type { Metadata } from "next";
import "./globals.css";
import { NavBar } from "@/components/layout/NavBar";
import { AuthGuard } from "@/components/layout/AuthGuard";

export const metadata: Metadata = {
  title: "Clarity",
  description: "Decision-quality coaching for League of Legends jungle players.",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body className="min-h-screen font-sans antialiased">
        <NavBar />
        <AuthGuard>
          <main className="mx-auto max-w-5xl px-6 py-8">{children}</main>
        </AuthGuard>
      </body>
    </html>
  );
}
```

- [ ] **Step 4: Delete `frontend/components/layout/DevPlayerBanner.tsx`**

- [ ] **Step 5: Run the frontend build and grep for remaining references**

```bash
cd frontend && npm run build && npm run lint
grep -rn "DEV_PLAYER_ID\|X-Player-Id\|dev-player\|DevPlayerBanner" frontend/app frontend/components frontend/lib
```

Expected: build and lint succeed; grep produces no output.

- [ ] **Step 6: Manual smoke check**

Start the stack (`docker-compose -f infrastructure/docker-compose.yml up -d postgres redis`, `dotnet run --project src/Clarity.Api`, `cd frontend && npm run dev`) and confirm in a browser: visiting `/dashboard` while logged out redirects to `/login`; registering then logging in lands on `/dashboard` with real data loading (Authorization header visible in the Network tab, no `X-Player-Id`); "Log out" returns to `/login` and revisiting a protected route redirects again.

- [ ] **Step 7: Commit**

```bash
git add frontend/app/login/ frontend/components/layout/AuthGuard.tsx frontend/app/layout.tsx
git rm frontend/components/layout/DevPlayerBanner.tsx
git commit -m "feat(frontend): real login/register flow and route guard, remove dev-mode banner"
```

---

### Task 12: Final verification

**Files:** none (verification only).

- [ ] **Step 1: Full-repo grep for the placeholder header**

```bash
grep -rn "X-Player-Id" --include="*.cs" --include="*.ts" --include="*.tsx" src/ tests/ frontend/app frontend/components frontend/lib desktop/
```

Expected: no output. (Historical docs — `clarity-master-implementation-plan.md`, `docs/superpowers/plans/2026-08-25-account-linking.md`, `docs/superpowers/plans/2026-08-26-frontend-ui.md` — are execution history and are deliberately excluded; note this exclusion explicitly when reporting the grep result.)

- [ ] **Step 2: Full backend build and test**

```bash
dotnet build
dotnet test
```

Expected: zero errors, zero failing tests, across every project (`Clarity.Domain.Tests`, `Clarity.Persistence` via `Clarity.Api.IntegrationTests`, `Clarity.Analysis.Tests`, `Clarity.Analysis.FixtureTests`, `Clarity.Ingestion.Tests`, `Clarity.AiCoach.Tests`, `Clarity.ChampionAdvisor.Tests`, `Clarity.Api.IntegrationTests`).

- [ ] **Step 3: Full frontend build, lint, and test**

```bash
cd frontend
npm run build
npm run lint
npm test
```

Expected: zero errors, zero failing tests.

- [ ] **Step 4: Fix any failures found in Steps 1–3 before reporting completion**

If anything fails, fix the root cause (do not skip/weaken a test to make it pass — see Global Constraints) and re-run the relevant step until green.

- [ ] **Step 5: Final report**

Summarize: every file created/modified (by task), confirmation of each validation step above with its actual output, the CSRF applicability confirmation (bearer-token-in-header, no cookie storage, so CSRF protection is correctly not needed — Global Constraints), and any Spec §22 ambiguity worth flagging back to the user (candidates already identified during planning: refresh tokens are stored unhashed in the `refresh_tokens` table, matching `AuthCore`'s own existing convention, rather than hashed-at-rest like passwords — a reasonable future hardening, not done here since it would diverge from the inferred convention this phase was asked to match).
