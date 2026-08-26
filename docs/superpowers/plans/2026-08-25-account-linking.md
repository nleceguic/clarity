# Account Linking (Phase 5 / REQ-DATA-001) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement REQ-DATA-001 — resolve a Riot ID (`gameName#tagLine`) to a PUUID via the Phase 4 `IRiotApiClient`, and persist an idempotent, ownership-exclusive link between that Riot account and a Clarity `Player`, exposed via `POST /api/v1/accounts/link`.

**Architecture:** `AccountLinkingService` (new, in `Clarity.Ingestion/AccountLinking/`) orchestrates three sequential `IRiotApiClient` calls (Account-V1 → Summoner-V4 → League-V4), pattern-matches each `RiotApiResult<T>` into either a value or a typed domain exception, then reads/writes through `IAccountRepository` (extended in `Clarity.Persistence`) keyed on the Riot-assigned PUUID — the one identifier guaranteed unique at the database level. `AccountsController` (new, in `Clarity.Api`) is a thin HTTP adapter: reads a placeholder `X-Player-Id` header, calls the service, and maps the service's typed exceptions to 404/409/503/502. No rate limiting, retry, match ingestion, or real auth — those stay out of scope per Phases 6/18.

**Tech Stack:** EF Core 9 (Npgsql, snake_case convention — already wired via `ClarityDbContextOptionsBuilderExtensions`), ASP.NET Core Web API controllers, xUnit 2.9.2, Testcontainers.PostgreSql (already a package in `Clarity.Api.IntegrationTests`).

## Global Constraints

- `TargetFramework=net9.0`, `Nullable=enable`, `ImplicitUsings=enable`, file-scoped namespaces, UTF-8-BOM/CRLF for `.cs` (`.editorconfig` — run `dotnet format` before final verification, same as Phase 4).
- `Directory.Build.props`: `TreatWarningsAsErrors=true` for `src/`; `tests/Directory.Build.props` overrides to `false`.
- Do not implement match ingestion, a rate limiter, or real JWT auth (Phases 6/18). The `X-Player-Id` header check is a placeholder — every place it appears must say so in a comment, and the final summary must call it out explicitly.
- No new third-party dependencies. Test doubles for `IRiotApiClient`/`IAccountRepository` are hand-written (matching this repo's existing convention — Phase 4's `Ingestion.Tests` uses a hand-written fake `HttpMessageHandler` rather than a mocking library; no mocking framework is referenced anywhere in the solution today).
- **Deviation from the literal file-scope list, both necessary and called out up front:**
  1. `src/Clarity.Domain/Entities/Account.cs` must gain the new columns' backing CLR properties — EF Core configuration cannot map a column with no property, and shadow properties would make the new data inaccessible to strongly-typed C# (the service needs `SummonerLevel`/`CurrentRank*` in the response). This is a 4-line, purely additive change to the entity already at the center of this phase.
  2. `src/Clarity.Api/Program.cs` (and `appsettings.json`) must register `ClarityDbContext`, `IRiotApiClient`, `IAccountRepository`, and `IAccountLinkingService` in DI — otherwise `AccountsController` cannot be constructed by the framework and the feature does not run. Phase 3 already established `Program.cs` as the sole composition root; there is nowhere else this wiring could go.

## File Structure

```
src/Clarity.Domain/Entities/Account.cs                                   (modify — add 4 properties)

src/Clarity.Persistence/Configurations/AccountConfiguration.cs           (modify — map 4 new columns)
src/Clarity.Persistence/Repositories/AccountRepository.cs                (modify — add GetByPlayerAndRegionAsync, UpdateAsync)
src/Clarity.Persistence/Migrations/{ts}_AddAccountSummonerAndRank.cs      (generated)
src/Clarity.Persistence/Migrations/{ts}_AddAccountSummonerAndRank.Designer.cs (generated)
src/Clarity.Persistence/Migrations/ClarityDbContextModelSnapshot.cs      (regenerated)

src/Clarity.Ingestion/AccountLinking/IAccountLinkingService.cs
src/Clarity.Ingestion/AccountLinking/AccountLinkingService.cs
src/Clarity.Ingestion/AccountLinking/AccountLinkingExceptions.cs         (AccountLinkingException base + 4 derived)

src/Clarity.Contracts/Accounts/LinkAccountRequest.cs
src/Clarity.Contracts/Accounts/LinkAccountResponse.cs                    (LinkAccountResponse + CurrentRankResponse)
src/Clarity.Contracts/Class1.cs                                         (delete — scaffold placeholder)

src/Clarity.Api/Controllers/AccountsController.cs
src/Clarity.Api/Program.cs                                              (modify — DI wiring)
src/Clarity.Api/appsettings.json                                        (modify — RiotApi region defaults)

tests/Clarity.Ingestion.Tests/AccountLinking/FakeRiotApiClient.cs
tests/Clarity.Ingestion.Tests/AccountLinking/FakeAccountRepository.cs
tests/Clarity.Ingestion.Tests/AccountLinking/AccountLinkingServiceTests.cs

tests/Clarity.Api.IntegrationTests/Repositories/AccountRepositoryTests.cs
tests/Clarity.Api.IntegrationTests/Fakes/FixtureHttpMessageHandler.cs   (small local copy of the Phase 4 pattern)
tests/Clarity.Api.IntegrationTests/Fakes/SingleClientHttpClientFactory.cs
tests/Clarity.Api.IntegrationTests/Controllers/AccountsControllerTests.cs
```

**Design decision — integration test shape:** the spec asks for an integration test "exercising the full POST endpoint end to end." This repo has no `WebApplicationFactory`/Kestrel-hosted test anywhere yet (`MatchRepositoryTests`/`ParticipantRepositoryTests` both new up the real repository class directly against the Testcontainers-backed `ClarityDbContext`). Introducing a full HTTP-hosted test harness would be new test infrastructure with no precedent in the repo and would require making the top-level-statements `Program` class public (via `partial class Program {}`) purely for test visibility. Instead, `AccountsControllerTests` new-s up the real `AccountsController` with its real dependency chain (`AccountLinkingService` → `AccountRepository` → real Testcontainers Postgres; `AccountLinkingService` → `RiotApiClient` → fake `HttpMessageHandler`) and invokes the controller action method directly, asserting on the returned `IActionResult`. This exercises every real layer the spec calls out (Postgres, the fake Riot transport, the full service/repository chain) without adding unprecedented test machinery. Flagged for confirmation in the final summary.

---

## Task 1: Domain entity + persistence config + migration

**Files:**
- Modify: `src/Clarity.Domain/Entities/Account.cs`
- Modify: `src/Clarity.Persistence/Configurations/AccountConfiguration.cs`
- Generate: EF Core migration

**Interfaces:**
- Produces: `Account.SummonerLevel` (`long`, required), `Account.CurrentRankTier` (`string?`), `Account.CurrentRankDivision` (`string?`), `Account.CurrentRankLeaguePoints` (`int?`) — consumed by `AccountLinkingService` (Task 3) and `AccountsController` (Task 4).

- [ ] **Step 1: Add the four properties to `Account.cs`**

```csharp
namespace Clarity.Domain.Entities;

/// <summary>A linked Riot account. 1—N <see cref="Match"/> participation via <see cref="Participant"/>.</summary>
public sealed class Account
{
    public required Guid Id { get; init; }
    public required Guid PlayerId { get; init; }
    public required string Puuid { get; init; }
    public required string RiotGameName { get; set; }
    public required string RiotTagLine { get; set; }
    public required string Region { get; init; }
    public bool IsVerified { get; set; }
    public required DateTimeOffset LinkedAtUtc { get; init; }
    public DateTimeOffset? LastSyncedAtUtc { get; set; }

    /// <summary>Cached from Summoner-V4 at link/re-link time (Spec REQ-DATA-001).</summary>
    public required long SummonerLevel { get; set; }

    /// <summary>Cached ranked-solo (RANKED_SOLO_5x5) tier/division/LP from League-V4 at link/re-link time. All three are null together when the account is unranked in solo queue.</summary>
    public string? CurrentRankTier { get; set; }
    public string? CurrentRankDivision { get; set; }
    public int? CurrentRankLeaguePoints { get; set; }
}
```

- [ ] **Step 2: Map the new columns in `AccountConfiguration.cs`**

```csharp
using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("accounts", "ingestion");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.PlayerId).IsRequired();
        builder.Property(a => a.Puuid).IsRequired();
        builder.Property(a => a.RiotGameName).IsRequired();
        builder.Property(a => a.RiotTagLine).IsRequired();
        builder.Property(a => a.Region).IsRequired();
        builder.Property(a => a.IsVerified).IsRequired();
        builder.Property(a => a.LinkedAtUtc).IsRequired();
        builder.Property(a => a.SummonerLevel).IsRequired();
        builder.Property(a => a.CurrentRankTier);
        builder.Property(a => a.CurrentRankDivision);
        builder.Property(a => a.CurrentRankLeaguePoints);

        builder.HasIndex(a => a.Puuid).IsUnique();
    }
}
```

(Unchanged: the unique index on `Puuid` — confirmed already present from Phase 2, satisfying REQ-DATA-001's "single ownership enforced at the database level" requirement. No new migration needed for that part.)

- [ ] **Step 3: Build to confirm the entity/config changes compile**

Run: `dotnet build src/Clarity.Persistence/Clarity.Persistence.csproj`
Expected: succeeds.

- [ ] **Step 4: Generate the EF Core migration**

Run (from repo root, same process as Phase 2's `Initial` migration):
```bash
dotnet ef migrations add AddAccountSummonerLevelAndRank \
  --project src/Clarity.Persistence \
  --startup-project src/Clarity.Persistence \
  --output-dir Migrations
```
Expected: creates `{timestamp}_AddAccountSummonerLevelAndRank.cs` + `.Designer.cs`, and regenerates `ClarityDbContextModelSnapshot.cs`. Inspect the generated `Up()` — it should contain exactly 4 `AddColumn` calls against `accounts`/`ingestion` for `summoner_level` (bigint, not nullable), `current_rank_tier` (text, nullable), `current_rank_division` (text, nullable), `current_rank_league_points` (integer, nullable), and nothing else. If it contains unrelated diffs, something in the model changed unexpectedly — investigate before proceeding.

- [ ] **Step 5: Commit**

```bash
git add src/Clarity.Domain/Entities/Account.cs src/Clarity.Persistence/Configurations/AccountConfiguration.cs src/Clarity.Persistence/Migrations/
git commit -m "feat(persistence): add summoner level and cached rank columns to accounts"
```

---

## Task 2: Repository methods

**Files:**
- Modify: `src/Clarity.Persistence/Repositories/AccountRepository.cs`

**Interfaces:**
- Produces: `IAccountRepository.GetByPlayerAndRegionAsync(Guid, string, CancellationToken)`, `IAccountRepository.UpdateAsync(Account, CancellationToken)` — consumed by `AccountLinkingService` (Task 3, `UpdateAsync` only — `GetByPlayerAndRegionAsync` is provided per the spec's explicit method list for future controller endpoints, e.g. "list my linked accounts", not yet wired to a caller this phase) and directly exercised by `AccountRepositoryTests` (this task's test).

- [ ] **Step 1: Extend `AccountRepository.cs`**

```csharp
using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IAccountRepository
{
    Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Account?> GetByPuuidAsync(string puuid, CancellationToken cancellationToken = default);
    Task<Account?> GetByPlayerAndRegionAsync(Guid playerId, string region, CancellationToken cancellationToken = default);
    Task AddAsync(Account account, CancellationToken cancellationToken = default);
    Task UpdateAsync(Account account, CancellationToken cancellationToken = default);
}

public sealed class AccountRepository(ClarityDbContext dbContext) : IAccountRepository
{
    public Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Accounts.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<Account?> GetByPuuidAsync(string puuid, CancellationToken cancellationToken = default) =>
        dbContext.Accounts.SingleOrDefaultAsync(a => a.Puuid == puuid, cancellationToken);

    public Task<Account?> GetByPlayerAndRegionAsync(Guid playerId, string region, CancellationToken cancellationToken = default) =>
        dbContext.Accounts.SingleOrDefaultAsync(a => a.PlayerId == playerId && a.Region == region, cancellationToken);

    public async Task AddAsync(Account account, CancellationToken cancellationToken = default)
    {
        await dbContext.Accounts.AddAsync(account, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Account account, CancellationToken cancellationToken = default)
    {
        dbContext.Accounts.Update(account);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
```

- [ ] **Step 2: Write `tests/Clarity.Api.IntegrationTests/Repositories/AccountRepositoryTests.cs`**

```csharp
using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;
using Xunit;

namespace Clarity.Api.IntegrationTests.Repositories;

[Collection(PostgresCollection.Name)]
public sealed class AccountRepositoryTests(PostgresFixture fixture)
{
    private static Account NewAccount(Guid playerId, string puuid, string region = "euw1") => new()
    {
        Id = Guid.CreateVersion7(),
        PlayerId = playerId,
        Puuid = puuid,
        RiotGameName = "Faded Sky",
        RiotTagLine = "EUW",
        Region = region,
        IsVerified = true,
        LinkedAtUtc = DateTimeOffset.UtcNow,
        SummonerLevel = 250,
    };

    private async Task<Guid> CreatePlayerAsync()
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player
        {
            Id = Guid.CreateVersion7(),
            DisplayName = "Test Player",
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
        dbContext.Players.Add(player);
        await dbContext.SaveChangesAsync();
        return player.Id;
    }

    [Fact]
    public async Task AddAsync_Then_GetByPuuidAsync_ReturnsTheStoredAccount()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var repository = new AccountRepository(dbContext);
        var puuid = $"puuid-{Guid.CreateVersion7()}";

        await repository.AddAsync(NewAccount(playerId, puuid));

        var retrieved = await repository.GetByPuuidAsync(puuid);

        Assert.NotNull(retrieved);
        Assert.Equal(playerId, retrieved.PlayerId);
        Assert.Equal(250, retrieved.SummonerLevel);
    }

    [Fact]
    public async Task GetByPlayerAndRegionAsync_ReturnsTheMatchingAccount()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var repository = new AccountRepository(dbContext);
        var puuid = $"puuid-{Guid.CreateVersion7()}";

        await repository.AddAsync(NewAccount(playerId, puuid, region: "na1"));

        var retrieved = await repository.GetByPlayerAndRegionAsync(playerId, "na1");

        Assert.NotNull(retrieved);
        Assert.Equal(puuid, retrieved.Puuid);
    }

    [Fact]
    public async Task UpdateAsync_PersistsChangesToSummonerLevelAndRank()
    {
        var playerId = await CreatePlayerAsync();
        var puuid = $"puuid-{Guid.CreateVersion7()}";

        await using (var dbContext = fixture.CreateDbContext())
        {
            await new AccountRepository(dbContext).AddAsync(NewAccount(playerId, puuid));
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            var repository = new AccountRepository(dbContext);
            var account = await repository.GetByPuuidAsync(puuid);
            Assert.NotNull(account);

            account.SummonerLevel = 300;
            account.CurrentRankTier = "GOLD";
            account.CurrentRankDivision = "II";
            account.CurrentRankLeaguePoints = 42;

            await repository.UpdateAsync(account);
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            var retrieved = await new AccountRepository(dbContext).GetByPuuidAsync(puuid);
            Assert.NotNull(retrieved);
            Assert.Equal(300, retrieved.SummonerLevel);
            Assert.Equal("GOLD", retrieved.CurrentRankTier);
            Assert.Equal("II", retrieved.CurrentRankDivision);
            Assert.Equal(42, retrieved.CurrentRankLeaguePoints);
        }
    }
}
```

- [ ] **Step 3: Build (schema not yet up to date — this just checks compilation)**

Run: `dotnet build Clarity.sln`
Expected: succeeds.

- [ ] **Step 4: Commit**

```bash
git add src/Clarity.Persistence/Repositories/AccountRepository.cs tests/Clarity.Api.IntegrationTests/Repositories/AccountRepositoryTests.cs
git commit -m "feat(persistence): add GetByPlayerAndRegionAsync/UpdateAsync to AccountRepository"
```

---

## Task 3: AccountLinkingService

**Files:**
- Create: `src/Clarity.Ingestion/AccountLinking/AccountLinkingExceptions.cs`
- Create: `src/Clarity.Ingestion/AccountLinking/IAccountLinkingService.cs`
- Create: `src/Clarity.Ingestion/AccountLinking/AccountLinkingService.cs`

**Interfaces:**
- Consumes (Phase 4): `IRiotApiClient`, `RiotApiResult<T>`, `AccountDto`, `SummonerDto`, `LeagueEntryDto`.
- Consumes (Task 2): `IAccountRepository`.
- Produces: `IAccountLinkingService.LinkAccountAsync(Guid playerId, string gameName, string tagLine, string region, CancellationToken)` returning `Task<Account>` — consumed by `AccountsController` (Task 4).
- Produces exception types `AccountNotFoundException`, `AccountAlreadyLinkedException`, `RiotApiRateLimitedException`, `RiotApiUnexpectedResponseException` (all `: AccountLinkingException`) — pattern-matched by `AccountsController` (Task 4).

- [ ] **Step 1: Write `AccountLinkingExceptions.cs`**

```csharp
namespace Clarity.Ingestion.AccountLinking;

/// <summary>Base type for every domain-level failure <see cref="IAccountLinkingService"/> can raise.</summary>
public abstract class AccountLinkingException(string message) : Exception(message);

/// <summary>Riot has no account for the given Riot ID (Account-V1 returned 404).</summary>
public sealed class AccountNotFoundException(string gameName, string tagLine)
    : AccountLinkingException($"No Riot account found for '{gameName}#{tagLine}'.");

/// <summary>
/// The resolved PUUID is already linked to a different Clarity player. Ownership is exclusive —
/// one Riot account maps to exactly one Clarity player (REQ-DATA-001), enforced here and by the
/// unique index on accounts.puuid at the database level.
/// </summary>
public sealed class AccountAlreadyLinkedException(string puuid, Guid linkedToPlayerId)
    : AccountLinkingException($"Riot account '{puuid}' is already linked to a different player.")
{
    public string Puuid { get; } = puuid;
    public Guid LinkedToPlayerId { get; } = linkedToPlayerId;
}

/// <summary>Riot rate-limited one of the calls needed to complete the link. Carries Riot's Retry-After hint, if any, through to the HTTP layer.</summary>
public sealed class RiotApiRateLimitedException(TimeSpan? retryAfter)
    : AccountLinkingException("The Riot API is rate-limited; try again later.")
{
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

/// <summary>Riot returned a response Clarity could not parse. Distinct from rate-limited/not-found so callers can tell a Riot-side schema surprise apart from an expected outcome.</summary>
public sealed class RiotApiUnexpectedResponseException(string message) : AccountLinkingException(message);
```

- [ ] **Step 2: Write `IAccountLinkingService.cs`**

```csharp
using Clarity.Domain.Entities;

namespace Clarity.Ingestion.AccountLinking;

public interface IAccountLinkingService
{
    /// <summary>
    /// Resolves <paramref name="gameName"/>#<paramref name="tagLine"/> to a PUUID and persists a
    /// verified link to <paramref name="playerId"/>. Idempotent: re-linking an already-linked
    /// account to the SAME player refreshes cached summoner/rank data instead of duplicating the
    /// row. Throws <see cref="AccountAlreadyLinkedException"/> if the PUUID is linked to a
    /// different player, <see cref="AccountNotFoundException"/> if Riot has no such account,
    /// <see cref="RiotApiRateLimitedException"/> if Riot rate-limited any call in the chain.
    /// </summary>
    Task<Account> LinkAccountAsync(
        Guid playerId, string gameName, string tagLine, string region, CancellationToken cancellationToken = default);
}
```

- [ ] **Step 3: Write `AccountLinkingService.cs`**

```csharp
using Clarity.Domain.Entities;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.RiotApi.Models;
using Clarity.Persistence.Repositories;

namespace Clarity.Ingestion.AccountLinking;

public sealed class AccountLinkingService(IRiotApiClient riotApiClient, IAccountRepository accountRepository)
    : IAccountLinkingService
{
    private const string RankedSoloQueueType = "RANKED_SOLO_5x5";

    public async Task<Account> LinkAccountAsync(
        Guid playerId, string gameName, string tagLine, string region, CancellationToken cancellationToken = default)
    {
        var accountDto = await ResolveAsync(
            riotApiClient.GetAccountByRiotIdAsync(gameName, tagLine, cancellationToken),
            () => new AccountNotFoundException(gameName, tagLine));

        var summonerDto = await ResolveAsync(
            riotApiClient.GetSummonerByPuuidAsync(accountDto.Puuid, cancellationToken),
            () => new AccountNotFoundException(gameName, tagLine));

        var leagueEntries = await ResolveLeagueEntriesAsync(accountDto.Puuid, cancellationToken);
        var soloQueueEntry = leagueEntries.FirstOrDefault(e => e.QueueType == RankedSoloQueueType);

        var existing = await accountRepository.GetByPuuidAsync(accountDto.Puuid, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        if (existing is not null)
        {
            if (existing.PlayerId != playerId)
            {
                throw new AccountAlreadyLinkedException(accountDto.Puuid, existing.PlayerId);
            }

            existing.RiotGameName = accountDto.GameName ?? gameName;
            existing.RiotTagLine = accountDto.TagLine ?? tagLine;
            existing.IsVerified = true;
            existing.SummonerLevel = summonerDto.SummonerLevel;
            existing.CurrentRankTier = soloQueueEntry?.Tier;
            existing.CurrentRankDivision = soloQueueEntry?.Rank;
            existing.CurrentRankLeaguePoints = soloQueueEntry?.LeaguePoints;
            existing.LastSyncedAtUtc = now;

            await accountRepository.UpdateAsync(existing, cancellationToken);
            return existing;
        }

        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = playerId,
            Puuid = accountDto.Puuid,
            RiotGameName = accountDto.GameName ?? gameName,
            RiotTagLine = accountDto.TagLine ?? tagLine,
            Region = region,
            IsVerified = true,
            LinkedAtUtc = now,
            LastSyncedAtUtc = now,
            SummonerLevel = summonerDto.SummonerLevel,
            CurrentRankTier = soloQueueEntry?.Tier,
            CurrentRankDivision = soloQueueEntry?.Rank,
            CurrentRankLeaguePoints = soloQueueEntry?.LeaguePoints,
        };

        await accountRepository.AddAsync(account, cancellationToken);
        return account;
    }

    private static async Task<T> ResolveAsync<T>(
        Task<RiotApiResult<T>> resultTask, Func<AccountLinkingException> notFoundFactory)
    {
        var result = await resultTask;
        return result switch
        {
            RiotApiResult<T>.Success success => success.Value,
            RiotApiResult<T>.NotFound => throw notFoundFactory(),
            RiotApiResult<T>.RateLimited rateLimited => throw new RiotApiRateLimitedException(rateLimited.RetryAfter),
            RiotApiResult<T>.ParseError parseError => throw new RiotApiUnexpectedResponseException(parseError.Message),
            _ => throw new InvalidOperationException($"Unhandled {nameof(RiotApiResult<T>)} case."),
        };
    }

    private async Task<IReadOnlyList<LeagueEntryDto>> ResolveLeagueEntriesAsync(
        string puuid, CancellationToken cancellationToken)
    {
        var result = await riotApiClient.GetLeagueEntriesByPuuidAsync(puuid, cancellationToken);
        return result switch
        {
            RiotApiResult<IReadOnlyList<LeagueEntryDto>>.Success success => success.Value,
            // An unranked player is a valid outcome, not an error — Riot's own by-puuid endpoint
            // returns 200 with an empty array for this case in practice; NotFound is handled the
            // same way defensively so it never blocks a link that otherwise fully succeeded.
            RiotApiResult<IReadOnlyList<LeagueEntryDto>>.NotFound => [],
            RiotApiResult<IReadOnlyList<LeagueEntryDto>>.RateLimited rateLimited =>
                throw new RiotApiRateLimitedException(rateLimited.RetryAfter),
            RiotApiResult<IReadOnlyList<LeagueEntryDto>>.ParseError parseError =>
                throw new RiotApiUnexpectedResponseException(parseError.Message),
            _ => throw new InvalidOperationException($"Unhandled {nameof(RiotApiResult<IReadOnlyList<LeagueEntryDto>>)} case."),
        };
    }
}
```

- [ ] **Step 4: Build**

Run: `dotnet build src/Clarity.Ingestion/Clarity.Ingestion.csproj`
Expected: succeeds.

- [ ] **Step 5: Commit**

```bash
git add src/Clarity.Ingestion/AccountLinking/
git commit -m "feat(ingestion): add AccountLinkingService (REQ-DATA-001)"
```

---

## Task 4: Unit tests for AccountLinkingService

**Files:**
- Create: `tests/Clarity.Ingestion.Tests/AccountLinking/FakeRiotApiClient.cs`
- Create: `tests/Clarity.Ingestion.Tests/AccountLinking/FakeAccountRepository.cs`
- Create: `tests/Clarity.Ingestion.Tests/AccountLinking/AccountLinkingServiceTests.cs`

**Interfaces:**
- Consumes Task 3's `IAccountLinkingService`/`AccountLinkingService`/exceptions and Task 2's `IAccountRepository`.

- [ ] **Step 1: Write `FakeRiotApiClient.cs`**

```csharp
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.RiotApi.Models;

namespace Clarity.Ingestion.Tests.AccountLinking;

/// <summary>Hand-written test double — this repo has no mocking framework dependency; Phase 4 established the hand-written-fake convention (see Ingestion.Tests/Fakes).</summary>
internal sealed class FakeRiotApiClient : IRiotApiClient
{
    public RiotApiResult<AccountDto> AccountResult { get; set; } = new RiotApiResult<AccountDto>.NotFound();
    public RiotApiResult<SummonerDto> SummonerResult { get; set; } = new RiotApiResult<SummonerDto>.NotFound();
    public RiotApiResult<IReadOnlyList<LeagueEntryDto>> LeagueEntriesResult { get; set; } =
        new RiotApiResult<IReadOnlyList<LeagueEntryDto>>.Success([]);

    public Task<RiotApiResult<AccountDto>> GetAccountByRiotIdAsync(
        string gameName, string tagLine, CancellationToken cancellationToken = default) =>
        Task.FromResult(AccountResult);

    public Task<RiotApiResult<SummonerDto>> GetSummonerByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default) =>
        Task.FromResult(SummonerResult);

    public Task<RiotApiResult<IReadOnlyList<LeagueEntryDto>>> GetLeagueEntriesByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default) =>
        Task.FromResult(LeagueEntriesResult);

    public Task<RiotApiResult<IReadOnlyList<string>>> GetMatchIdsByPuuidAsync(
        string puuid, int count = 20, int start = 0, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Not used by AccountLinkingService.");

    public Task<RiotApiResult<MatchDto>> GetMatchByIdAsync(
        string matchId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Not used by AccountLinkingService.");

    public Task<RiotApiResult<MatchTimelineDto>> GetMatchTimelineByIdAsync(
        string matchId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Not used by AccountLinkingService.");
}
```

- [ ] **Step 2: Write `FakeAccountRepository.cs`**

```csharp
using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;

namespace Clarity.Ingestion.Tests.AccountLinking;

internal sealed class FakeAccountRepository : IAccountRepository
{
    private readonly Dictionary<Guid, Account> _byId = [];

    public int AddCallCount { get; private set; }
    public int UpdateCallCount { get; private set; }

    public void Seed(Account account) => _byId[account.Id] = account;

    public Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_byId.GetValueOrDefault(id));

    public Task<Account?> GetByPuuidAsync(string puuid, CancellationToken cancellationToken = default) =>
        Task.FromResult(_byId.Values.SingleOrDefault(a => a.Puuid == puuid));

    public Task<Account?> GetByPlayerAndRegionAsync(
        Guid playerId, string region, CancellationToken cancellationToken = default) =>
        Task.FromResult(_byId.Values.SingleOrDefault(a => a.PlayerId == playerId && a.Region == region));

    public Task AddAsync(Account account, CancellationToken cancellationToken = default)
    {
        AddCallCount++;
        _byId[account.Id] = account;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Account account, CancellationToken cancellationToken = default)
    {
        UpdateCallCount++;
        _byId[account.Id] = account;
        return Task.CompletedTask;
    }
}
```

- [ ] **Step 3: Write `AccountLinkingServiceTests.cs`**

```csharp
using Clarity.Ingestion.AccountLinking;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.RiotApi.Models;

namespace Clarity.Ingestion.Tests.AccountLinking;

public sealed class AccountLinkingServiceTests
{
    private const string Puuid = "test-puuid-123";

    private static AccountDto SuccessAccountDto() => new() { Puuid = Puuid, GameName = "Faded Sky", TagLine = "EUW" };
    private static SummonerDto SuccessSummonerDto(long level = 250) => new()
    {
        Puuid = Puuid, ProfileIconId = 1, RevisionDate = 1732300800000, SummonerLevel = level,
    };
    private static LeagueEntryDto SoloQueueEntry(string tier = "GOLD", string rank = "II", int lp = 42) => new()
    {
        Puuid = Puuid, QueueType = "RANKED_SOLO_5x5", Tier = tier, Rank = rank, LeaguePoints = lp,
        Wins = 50, Losses = 45, HotStreak = false, Veteran = false, FreshBlood = false, Inactive = false,
    };

    private static FakeRiotApiClient SuccessfulClient() => new()
    {
        AccountResult = new RiotApiResult<AccountDto>.Success(SuccessAccountDto()),
        SummonerResult = new RiotApiResult<SummonerDto>.Success(SuccessSummonerDto()),
        LeagueEntriesResult = new RiotApiResult<IReadOnlyList<LeagueEntryDto>>.Success([SoloQueueEntry()]),
    };

    [Fact]
    public async Task LinkAccountAsync_NewAccount_CreatesExactlyOneRowWithCorrectData()
    {
        var repository = new FakeAccountRepository();
        var service = new AccountLinkingService(SuccessfulClient(), repository);
        var playerId = Guid.CreateVersion7();

        var account = await service.LinkAccountAsync(playerId, "Faded Sky", "EUW", "euw1");

        Assert.Equal(1, repository.AddCallCount);
        Assert.Equal(0, repository.UpdateCallCount);
        Assert.Equal(playerId, account.PlayerId);
        Assert.Equal(Puuid, account.Puuid);
        Assert.Equal(250, account.SummonerLevel);
        Assert.Equal("GOLD", account.CurrentRankTier);
        Assert.Equal("II", account.CurrentRankDivision);
        Assert.Equal(42, account.CurrentRankLeaguePoints);
    }

    [Fact]
    public async Task LinkAccountAsync_AlreadyLinkedToSamePlayer_UpdatesInsteadOfDuplicating()
    {
        var repository = new FakeAccountRepository();
        var playerId = Guid.CreateVersion7();
        repository.Seed(new()
        {
            Id = Guid.CreateVersion7(), PlayerId = playerId, Puuid = Puuid,
            RiotGameName = "Old Name", RiotTagLine = "OLD", Region = "euw1",
            LinkedAtUtc = DateTimeOffset.UtcNow.AddDays(-30), SummonerLevel = 100,
        });
        var service = new AccountLinkingService(SuccessfulClient(), repository);

        var account = await service.LinkAccountAsync(playerId, "Faded Sky", "EUW", "euw1");

        Assert.Equal(0, repository.AddCallCount);
        Assert.Equal(1, repository.UpdateCallCount);
        Assert.Equal(250, account.SummonerLevel);
        Assert.Equal("GOLD", account.CurrentRankTier);
    }

    [Fact]
    public async Task LinkAccountAsync_AlreadyLinkedToDifferentPlayer_ThrowsAccountAlreadyLinkedException()
    {
        var repository = new FakeAccountRepository();
        var otherPlayerId = Guid.CreateVersion7();
        repository.Seed(new()
        {
            Id = Guid.CreateVersion7(), PlayerId = otherPlayerId, Puuid = Puuid,
            RiotGameName = "Faded Sky", RiotTagLine = "EUW", Region = "euw1",
            LinkedAtUtc = DateTimeOffset.UtcNow, SummonerLevel = 250,
        });
        var service = new AccountLinkingService(SuccessfulClient(), repository);
        var requestingPlayerId = Guid.CreateVersion7();

        var exception = await Assert.ThrowsAsync<AccountAlreadyLinkedException>(
            () => service.LinkAccountAsync(requestingPlayerId, "Faded Sky", "EUW", "euw1"));

        Assert.Equal(otherPlayerId, exception.LinkedToPlayerId);
        Assert.Equal(0, repository.AddCallCount);
        Assert.Equal(0, repository.UpdateCallCount);
    }

    [Fact]
    public async Task LinkAccountAsync_RiotIdNotFound_ThrowsAccountNotFoundException()
    {
        var client = new FakeRiotApiClient { AccountResult = new RiotApiResult<AccountDto>.NotFound() };
        var service = new AccountLinkingService(client, new FakeAccountRepository());

        await Assert.ThrowsAsync<AccountNotFoundException>(
            () => service.LinkAccountAsync(Guid.CreateVersion7(), "Nobody", "0000", "euw1"));
    }

    [Fact]
    public async Task LinkAccountAsync_RiotApiRateLimited_ThrowsRiotApiRateLimitedExceptionWithRetryAfter()
    {
        var client = new FakeRiotApiClient
        {
            AccountResult = new RiotApiResult<AccountDto>.RateLimited(TimeSpan.FromSeconds(5)),
        };
        var service = new AccountLinkingService(client, new FakeAccountRepository());

        var exception = await Assert.ThrowsAsync<RiotApiRateLimitedException>(
            () => service.LinkAccountAsync(Guid.CreateVersion7(), "Faded Sky", "EUW", "euw1"));

        Assert.Equal(TimeSpan.FromSeconds(5), exception.RetryAfter);
    }
}
```

- [ ] **Step 4: Run the tests**

Run: `dotnet test tests/Clarity.Ingestion.Tests/Clarity.Ingestion.Tests.csproj`
Expected: all pass, including the 7 pre-existing Phase 4 tests plus these 5 new ones.

- [ ] **Step 5: Commit**

```bash
git add tests/Clarity.Ingestion.Tests/AccountLinking/
git commit -m "test(ingestion): unit tests for AccountLinkingService"
```

---

## Task 5: Contracts DTOs

**Files:**
- Create: `src/Clarity.Contracts/Accounts/LinkAccountRequest.cs`
- Create: `src/Clarity.Contracts/Accounts/LinkAccountResponse.cs`
- Delete: `src/Clarity.Contracts/Class1.cs`

- [ ] **Step 1: Write `LinkAccountRequest.cs`**

```csharp
namespace Clarity.Contracts.Accounts;

public sealed record LinkAccountRequest(string GameName, string TagLine, string Region);
```

- [ ] **Step 2: Write `LinkAccountResponse.cs`**

```csharp
namespace Clarity.Contracts.Accounts;

public sealed record LinkAccountResponse(Guid AccountId, string Puuid, long SummonerLevel, CurrentRankResponse? CurrentRank);

public sealed record CurrentRankResponse(string Tier, string Division, int LeaguePoints);
```

- [ ] **Step 3: Delete the scaffold placeholder**

Run: `git rm src/Clarity.Contracts/Class1.cs`

- [ ] **Step 4: Build**

Run: `dotnet build src/Clarity.Contracts/Clarity.Contracts.csproj`
Expected: succeeds.

- [ ] **Step 5: Commit**

```bash
git add src/Clarity.Contracts/Accounts/
git commit -m "feat(contracts): add LinkAccountRequest/LinkAccountResponse"
```

---

## Task 6: AccountsController + DI wiring

**Files:**
- Create: `src/Clarity.Api/Controllers/AccountsController.cs`
- Modify: `src/Clarity.Api/Program.cs`
- Modify: `src/Clarity.Api/appsettings.json`

**Interfaces:**
- Consumes Task 3's `IAccountLinkingService` + exceptions, Task 5's `LinkAccountRequest`/`LinkAccountResponse`.

- [ ] **Step 1: Write `AccountsController.cs`**

```csharp
using Clarity.Contracts.Accounts;
using Clarity.Ingestion.AccountLinking;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

[ApiController]
[Route("api/v1/accounts")]
public sealed class AccountsController(IAccountLinkingService accountLinkingService) : ControllerBase
{
    [HttpPost("link")]
    public async Task<IActionResult> Link([FromBody] LinkAccountRequest request, CancellationToken cancellationToken)
    {
        // PLACEHOLDER AUTH — reads a required X-Player-Id header instead of validating a real
        // credential. This is NOT production-safe: anyone can claim to be any player by setting
        // this header themselves. It exists only to make REQ-DATA-001 testable end-to-end before
        // real auth exists. Replaced by JWT-based authentication in Phase 18 — every caller of
        // this endpoint must be revisited then.
        if (!Request.Headers.TryGetValue("X-Player-Id", out var header) ||
            !Guid.TryParse(header, out var playerId))
        {
            return Unauthorized(new { message = "X-Player-Id header is required (placeholder auth, Phase 18 replaces this)." });
        }

        if (string.IsNullOrWhiteSpace(request.GameName) ||
            string.IsNullOrWhiteSpace(request.TagLine) ||
            string.IsNullOrWhiteSpace(request.Region))
        {
            return BadRequest(new { message = "gameName, tagLine, and region are all required." });
        }

        try
        {
            var account = await accountLinkingService.LinkAccountAsync(
                playerId, request.GameName, request.TagLine, request.Region, cancellationToken);

            var currentRank = account.CurrentRankTier is null
                ? null
                : new CurrentRankResponse(account.CurrentRankTier, account.CurrentRankDivision!, account.CurrentRankLeaguePoints!.Value);

            return Ok(new LinkAccountResponse(account.Id, account.Puuid, account.SummonerLevel, currentRank));
        }
        catch (AccountNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (AccountAlreadyLinkedException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (RiotApiRateLimitedException ex)
        {
            if (ex.RetryAfter is { } retryAfter)
            {
                Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
            }

            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = ex.Message });
        }
        catch (RiotApiUnexpectedResponseException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { message = ex.Message });
        }
    }
}
```

- [ ] **Step 2: Wire DI in `Program.cs`**

```csharp
using Clarity.Ingestion.AccountLinking;
using Clarity.Ingestion.RiotApi;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContext<ClarityDbContext>(options => options
    .UseClarityDefaults(builder.Configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.")));

builder.Services.AddRiotApiClient(options =>
{
    options.ApiKey = builder.Configuration["RIOT_API_KEY"]
        ?? throw new InvalidOperationException("RIOT_API_KEY is not configured.");
    options.PlatformRegion = builder.Configuration["RiotApi:PlatformRegion"] ?? "euw1";
    options.ContinentalRegion = builder.Configuration["RiotApi:ContinentalRegion"] ?? "europe";
});

builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<IAccountLinkingService, AccountLinkingService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

// Liveness check only — no dependency verification yet (added once there's a meaningful
// dependency graph to check, e.g. DB connectivity).
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow }));

app.MapControllers();

app.Run();

// Exposed for future WebApplicationFactory-based integration tests (not used by Phase 5's own
// tests — see the plan's "Design decision — integration test shape" note).
public partial class Program;
```

Note the `public partial class Program;` at the bottom — top-level statements otherwise generate an `internal` `Program` class. This is a zero-behavior-change, forward-compatible addition (costs nothing today, and removes a future blocker the moment anyone *does* want a `WebApplicationFactory<Program>`-based test) — add it now since it's a one-line, no-risk change, but do not build any test infrastructure around it this phase.

- [ ] **Step 3: Add region defaults to `appsettings.json`**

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
  }
}
```

- [ ] **Step 4: Build**

Run: `dotnet build Clarity.sln`
Expected: succeeds.

- [ ] **Step 5: Commit**

```bash
git add src/Clarity.Api/Controllers/AccountsController.cs src/Clarity.Api/Program.cs src/Clarity.Api/appsettings.json
git commit -m "feat(api): add POST /api/v1/accounts/link with placeholder X-Player-Id auth"
```

---

## Task 7: Integration test

**Files:**
- Create: `tests/Clarity.Api.IntegrationTests/Fakes/FixtureHttpMessageHandler.cs`
- Create: `tests/Clarity.Api.IntegrationTests/Fakes/SingleClientHttpClientFactory.cs`
- Create: `tests/Clarity.Api.IntegrationTests/Controllers/AccountsControllerTests.cs`

- [ ] **Step 1: Write `Fakes/FixtureHttpMessageHandler.cs`**

```csharp
namespace Clarity.Api.IntegrationTests.Fakes;

/// <summary>Local copy of the Phase 4 Ingestion.Tests pattern — routes every request through a caller-supplied responder, never touches the network. Duplicated rather than shared across test assemblies since the Phase 4 original is internal to a different project.</summary>
internal sealed class FixtureHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(responder(request));
}
```

- [ ] **Step 2: Write `Fakes/SingleClientHttpClientFactory.cs`**

```csharp
namespace Clarity.Api.IntegrationTests.Fakes;

internal sealed class SingleClientHttpClientFactory(HttpClient client) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => client;
}
```

- [ ] **Step 3: Write `Controllers/AccountsControllerTests.cs`**

```csharp
using System.Net;
using Clarity.Api.Controllers;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Contracts.Accounts;
using Clarity.Domain.Entities;
using Clarity.Ingestion.AccountLinking;
using Clarity.Ingestion.RiotApi;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Xunit;

namespace Clarity.Api.IntegrationTests.Controllers;

[Collection(PostgresCollection.Name)]
public sealed class AccountsControllerTests(PostgresFixture fixture)
{
    private const string Puuid = "integration-test-puuid";

    private static AccountsController BuildController(
        Func<HttpRequestMessage, HttpResponseMessage> riotResponder,
        Persistence.ClarityDbContext dbContext,
        Guid callerPlayerId)
    {
        var httpClient = new HttpClient(new FixtureHttpMessageHandler(riotResponder));
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(httpClient),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));

        var accountRepository = new AccountRepository(dbContext);
        var service = new AccountLinkingService(riotClient, accountRepository);
        var controller = new AccountsController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        controller.Request.Headers["X-Player-Id"] = callerPlayerId.ToString();
        return controller;
    }

    private async Task<Guid> CreatePlayerAsync()
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Integration Test Player", CreatedAtUtc = DateTimeOffset.UtcNow };
        dbContext.Players.Add(player);
        await dbContext.SaveChangesAsync();
        return player.Id;
    }

    private static HttpResponseMessage RiotSuccessResponder(HttpRequestMessage request)
    {
        var path = request.RequestUri!.AbsolutePath;
        string json = path switch
        {
            var p when p.Contains("/riot/account/v1/accounts/by-riot-id/") =>
                $$"""{"puuid":"{{Puuid}}","gameName":"Faded Sky","tagLine":"EUW"}""",
            var p when p.Contains("/lol/summoner/v4/summoners/by-puuid/") =>
                $$"""{"puuid":"{{Puuid}}","profileIconId":1,"revisionDate":1732300800000,"summonerLevel":250}""",
            var p when p.Contains("/lol/league/v4/entries/by-puuid/") =>
                $$"""[{"leagueId":"league-1","puuid":"{{Puuid}}","queueType":"RANKED_SOLO_5x5","tier":"GOLD","rank":"II","leaguePoints":42,"wins":50,"losses":45,"hotStreak":false,"veteran":false,"freshBlood":false,"inactive":false}]""",
            _ => throw new InvalidOperationException($"Unexpected Riot API path: {path}"),
        };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };
    }

    [Fact]
    public async Task Link_NewAccount_ReturnsOkWithAccountData()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var controller = BuildController(RiotSuccessResponder, dbContext, playerId);

        var result = await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<LinkAccountResponse>(okResult.Value);
        Assert.Equal(Puuid, response.Puuid);
        Assert.Equal(250, response.SummonerLevel);
        Assert.NotNull(response.CurrentRank);
        Assert.Equal("GOLD", response.CurrentRank.Tier);
    }

    [Fact]
    public async Task Link_AccountAlreadyLinkedToDifferentPlayer_ReturnsConflict()
    {
        var firstPlayerId = await CreatePlayerAsync();
        var secondPlayerId = await CreatePlayerAsync();

        await using (var firstDbContext = fixture.CreateDbContext())
        {
            var firstController = BuildController(RiotSuccessResponder, firstDbContext, firstPlayerId);
            var firstResult = await firstController.Link(
                new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);
            Assert.IsType<OkObjectResult>(firstResult);
        }

        await using var secondDbContext = fixture.CreateDbContext();
        var secondController = BuildController(RiotSuccessResponder, secondDbContext, secondPlayerId);

        var secondResult = await secondController.Link(
            new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);

        var conflictResult = Assert.IsType<ConflictObjectResult>(secondResult);
        Assert.Equal(StatusCodes.Status409Conflict, conflictResult.StatusCode);
    }

    [Fact]
    public async Task Link_MissingPlayerIdHeader_ReturnsUnauthorized()
    {
        await using var dbContext = fixture.CreateDbContext();
        var httpClient = new HttpClient(new FixtureHttpMessageHandler(RiotSuccessResponder));
        var riotClient = new RiotApiClient(
            new SingleClientHttpClientFactory(httpClient),
            Options.Create(new RiotApiOptions { ApiKey = "test-key", PlatformRegion = "euw1", ContinentalRegion = "europe" }));
        var service = new AccountLinkingService(riotClient, new AccountRepository(dbContext));
        var controller = new AccountsController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        // Deliberately no X-Player-Id header set.

        var result = await controller.Link(new LinkAccountRequest("Faded Sky", "EUW", "euw1"), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }
}
```

- [ ] **Step 4: Run the integration tests**

Run: `dotnet test tests/Clarity.Api.IntegrationTests/Clarity.Api.IntegrationTests.csproj`
Expected: requires Docker (same as the existing `MatchRepositoryTests`/`ParticipantRepositoryTests` — if Docker is unavailable in the current environment, this is a pre-existing environment limitation, not a Phase 5 regression; confirm by checking the failure is `DockerUnavailableException`, identical in shape to the Phase 4 baseline). If Docker is available, all `AccountsControllerTests` and `AccountRepositoryTests` must pass.

- [ ] **Step 5: Commit**

```bash
git add tests/Clarity.Api.IntegrationTests/Fakes/ tests/Clarity.Api.IntegrationTests/Controllers/
git commit -m "test(api): integration tests for POST /api/v1/accounts/link"
```

---

## Task 8: Full-solution validation

- [ ] **Step 1:** `dotnet build Clarity.sln` — 0 errors, 0 warnings.
- [ ] **Step 2:** `dotnet test Clarity.sln` — `Clarity.Ingestion.Tests` all pass (12 tests: 7 Phase 4 + 5 new). `Clarity.Api.IntegrationTests` all pass if Docker is available; if not, confirm the failures are exactly the pre-existing `DockerUnavailableException` shape and nothing new.
- [ ] **Step 3:** `dotnet format --verify-no-changes` — passes (run `dotnet format` first if needed, same as Phase 4, then rebuild/re-test to confirm the formatting pass didn't change behavior).
- [ ] **Step 4:** Confirm the migration applies cleanly: the `PostgresFixture.InitializeAsync()` call to `dbContext.Database.MigrateAsync()` in the integration test run (Task 7, Step 4) IS this confirmation — if `AccountRepositoryTests`/`AccountsControllerTests` ran at all, the migration applied. If Docker is unavailable, additionally run `dotnet ef migrations script --project src/Clarity.Persistence --startup-project src/Clarity.Persistence --idempotent` and inspect the generated SQL by eye for correctness as a fallback check.
- [ ] **Step 5:** Walk each of the 4 acceptance criteria from the master plan against a named test:
  - "Linking a new account creates exactly one Account row with correct PUUID/summoner/rank data" → `AccountLinkingServiceTests.LinkAccountAsync_NewAccount_CreatesExactlyOneRowWithCorrectData` + `AccountsControllerTests.Link_NewAccount_ReturnsOkWithAccountData`.
  - "Re-linking the same Riot ID to the same player is idempotent (no duplicate row)" → `AccountLinkingServiceTests.LinkAccountAsync_AlreadyLinkedToSamePlayer_UpdatesInsteadOfDuplicating`.
  - "Linking a Riot ID already owned by a different player is rejected" → `AccountLinkingServiceTests.LinkAccountAsync_AlreadyLinkedToDifferentPlayer_ThrowsAccountAlreadyLinkedException` + `AccountsControllerTests.Link_AccountAlreadyLinkedToDifferentPlayer_ReturnsConflict`.
  - "All Riot API failure modes (404, 429) surface as sensible HTTP responses, not 500s" → `AccountLinkingServiceTests.LinkAccountAsync_RiotIdNotFound_ThrowsAccountNotFoundException` + `LinkAccountAsync_RiotApiRateLimited_ThrowsRiotApiRateLimitedExceptionWithRetryAfter`, mapped to 404/503 in `AccountsController.Link`.

## Self-Review Notes

- **Spec coverage:** all 5 implementation steps and both edge-case/security requirements from the master plan are covered by a task above. The two constraint deviations (Domain entity, Program.cs) are flagged up front in Global Constraints, not discovered mid-implementation.
- **Type consistency:** `IAccountLinkingService.LinkAccountAsync` signature is identical everywhere it's declared/called (Task 3 declares it, Task 6/7 call it). `RiotApiRateLimitedException.RetryAfter` (TimeSpan?) flows unchanged from `RiotApiResult<T>.RateLimited.RetryAfter` through to the controller's `Retry-After` header.
- **Open question to raise with the user (not resolved by this plan):** `region` is accepted generically per-request and stored on `Account.Region`, but Phase 4's `IRiotApiClient`/`RiotApiOptions` route to a single statically-configured region for the whole deployment — there's no per-call region override. This plan does not add one (out of scope, would touch Phase 4's `RiotApi` client). Practically: only whatever region `RiotApiOptions` is configured with (default `euw1`/`europe`) actually resolves correctly; a request claiming a different `region` string will still be routed against the configured region by the underlying client. Flag this explicitly in the final summary as the open question the master plan invites.
