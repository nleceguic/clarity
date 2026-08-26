# Riot API Client & Typed Models (Phase 4) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a typed, testable Riot API client in `Clarity.Ingestion` covering the five endpoints marked FEASIBLE in Project Spec §8.1 (Account-V1 by-riot-id, Summoner-V4 by-puuid, League-V4 entries by-puuid, Match-V5 match ids/by id/timeline), with DTOs matching Riot's real response shapes and a result type that distinguishes success/429/404/parse-error without throwing for expected outcomes.

**Architecture:** `IRiotApiClient` / `RiotApiClient` under `src/Clarity.Ingestion/RiotApi/`, using `IHttpClientFactory` with a named client `"RiotApi"`. Regional routing is fully configurable via `RiotApiOptions` (`PlatformRegion` for Summoner-V4/League-V4, `ContinentalRegion` for Account-V1/Match-V5) — never hardcoded. All six calls funnel through one private `GetAsync<T>` helper that classifies the HTTP response into a `RiotApiResult<T>` discriminated union (`Success`/`RateLimited`/`NotFound`/`ParseError`), throwing only for genuinely unexpected status codes or transport failures. Timeline events deserialize through a custom `JsonConverter<GameEventDto>` that switches on the `"type"` discriminator, falling back to `UnknownGameEventDto` for anything unrecognized. No rate limiting, retry, or persistence logic — that's Phase 5/6.

**Tech Stack:** .NET 9 / C# 13, `System.Text.Json` (BCL, no Newtonsoft), `Microsoft.Extensions.Http` for `IHttpClientFactory`, xUnit 2.9.2 + `Microsoft.NET.Test.Sdk` 17.12.0 (matches existing test projects — no Testcontainers needed here, everything is fixture-driven).

## Global Constraints

- Touch only `src/Clarity.Ingestion/**`, the new `tests/Clarity.Ingestion.Tests/**` project, and `Clarity.sln` (to register the new test project). Do not touch Phase 5/6 concerns (account linking, ingestion job, rate limiting, retries, persistence).
- `TargetFramework=net9.0`, `Nullable=enable`, `ImplicitUsings=enable` (match every other `.csproj` in the repo).
- Root `Directory.Build.props` sets `TreatWarningsAsErrors=true`; `tests/Directory.Build.props` overrides it back to `false` for test projects only — the new test project inherits that override automatically by living under `tests/`.
- `.editorconfig`: UTF-8-BOM for `.cs` files, file-scoped namespaces, 4-space indent, CRLF line endings — match this in every new file.
- No third-party Result-type library, no Refit/RestSharp, no Newtonsoft.Json. Only `System.Net.Http.Json` / `System.Text.Json` for serialization.
- No rate limiting, retry/backoff, DB persistence, or account-linking/match-ingestion logic in this phase.
- `dotnet format --verify-no-changes` must pass at the end — write code already in the repo's style rather than relying on a fix-up pass.
- Package versions: follow the repo's existing pattern of pinning to the `9.0.x` line used elsewhere (EFCore packages pin `9.0.19`); use `Microsoft.Extensions.Http` `9.0.0` (the GA release for net9, guaranteed published) unless restore resolves a newer `9.0.x` patch — either is acceptable, just stay on `9.0.x`.

---

## File Structure

```
src/Clarity.Ingestion/
  RiotApi/
    IRiotApiClient.cs
    RiotApiClient.cs
    RiotApiOptions.cs
    RiotApiResult.cs
    RiotApiUnexpectedStatusException.cs
    ServiceCollectionExtensions.cs
    Json/
      RiotApiJsonOptions.cs
      GameEventDtoJsonConverter.cs
    Models/
      AccountDto.cs
      SummonerDto.cs
      LeagueEntryDto.cs          (LeagueEntryDto + MiniSeriesDto)
      MatchDto.cs                (MatchDto + MatchMetadataDto + MatchInfoDto)
      ParticipantDto.cs
      PerksDto.cs                (PerksDto + PerkStatsDto + PerkStyleDto + PerkStyleSelectionDto)
      ChallengesDto.cs
      TeamDto.cs                 (TeamDto + BanDto + ObjectivesDto + ObjectiveDto)
      MatchTimelineDto.cs        (MatchTimelineDto + TimelineMetadataDto + TimelineInfoDto + TimelineParticipantDto)
      FrameDto.cs
      ParticipantFrameDto.cs     (ParticipantFrameDto + PositionDto + DamageStatsDto + ChampionStatsDto)
      Events/
        GameEventDto.cs
        ChampionKillEventDto.cs
        WardPlacedEventDto.cs
        WardKillEventDto.cs
        EliteMonsterKillEventDto.cs
        BuildingKillEventDto.cs
        ItemPurchasedEventDto.cs
        SkillLevelUpEventDto.cs
        LevelUpEventDto.cs
        UnknownGameEventDto.cs
  (Class1.cs deleted — scaffolded placeholder, no longer needed once real types exist)

tests/Clarity.Ingestion.Tests/
  Clarity.Ingestion.Tests.csproj
  Fixtures/
    account_lookup.json
    match_full.json
    timeline_full.json
    error_429.json
    error_404.json
    match_malformed.json
  Fakes/
    FixtureHttpMessageHandler.cs
    SingleClientHttpClientFactory.cs
  RiotApiClientTests.cs
```

Rationale: DTOs are grouped by the JSON object they physically nest inside (e.g. `MatchDto.cs` holds `Metadata`/`Info` wrapper records because they only ever exist attached to a match response and change together). Each of the 8 timeline event types gets its own file since each is independently testable and will grow its own fields over time. `RiotApi/Json/` isolates the polymorphic-deserialization mechanics from the plain-data DTOs.

---

## Task 1: Result type, options, and unexpected-status exception

**Files:**
- Create: `src/Clarity.Ingestion/RiotApi/RiotApiResult.cs`
- Create: `src/Clarity.Ingestion/RiotApi/RiotApiOptions.cs`
- Create: `src/Clarity.Ingestion/RiotApi/RiotApiUnexpectedStatusException.cs`
- Test: `tests/Clarity.Ingestion.Tests/Clarity.Ingestion.Tests.csproj` (created now, minimal, so Task 1 has somewhere to compile against — fixtures/fakes/real tests arrive in Task 6/7)

**Interfaces:**
- Produces: `RiotApiResult<T>` abstract record with nested sealed records `Success(T Value)`, `RateLimited(TimeSpan? RetryAfter)`, `NotFound()`, `ParseError(string Message)` — this is the return type every `IRiotApiClient` method in Task 5 uses.
- Produces: `RiotApiOptions { string ApiKey; string PlatformRegion; string ContinentalRegion; }` — consumed by `RiotApiClient` (Task 5) and `ServiceCollectionExtensions` (Task 5).
- Produces: `RiotApiUnexpectedStatusException(HttpStatusCode StatusCode, Uri RequestUri)` — thrown by `RiotApiClient.GetAsync<T>` (Task 5) for any status code that isn't 2xx/429/404.

- [ ] **Step 1: Create the test project**

Run:
```bash
dotnet new xunit -n Clarity.Ingestion.Tests -o tests/Clarity.Ingestion.Tests --framework net9.0
```

Then replace the generated `.csproj` with this (matches `tests/Clarity.Domain.Tests/Clarity.Domain.Tests.csproj` exactly, plus the Ingestion project reference):

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="coverlet.collector" Version="6.0.2" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.12.0" />
    <PackageReference Include="xunit" Version="2.9.2" />
    <PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" />
  </ItemGroup>

  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\Clarity.Ingestion\Clarity.Ingestion.csproj" />
  </ItemGroup>

</Project>
```

Delete the `dotnet new xunit` scaffolded `UnitTest1.cs` — it will be replaced by `RiotApiClientTests.cs` in Task 7.

- [ ] **Step 2: Add the new test project to Clarity.sln**

Run:
```bash
dotnet sln Clarity.sln add tests/Clarity.Ingestion.Tests/Clarity.Ingestion.Tests.csproj --solution-folder tests
```

- [ ] **Step 3: Write `RiotApiResult.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi;

/// <summary>
/// Outcome of a single Riot API call. Success/RateLimited/NotFound/ParseError are all expected,
/// non-exceptional outcomes — callers pattern-match on the concrete nested type rather than
/// catching exceptions. Genuinely unexpected failures (unmapped HTTP status, network unreachable)
/// still throw — see <see cref="RiotApiUnexpectedStatusException"/>.
/// </summary>
public abstract record RiotApiResult<T>
{
    private RiotApiResult()
    {
    }

    public sealed record Success(T Value) : RiotApiResult<T>;

    public sealed record RateLimited(TimeSpan? RetryAfter) : RiotApiResult<T>;

    public sealed record NotFound : RiotApiResult<T>;

    public sealed record ParseError(string Message) : RiotApiResult<T>;
}
```

- [ ] **Step 4: Write `RiotApiOptions.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi;

/// <summary>
/// Riot models two independent routing schemes (Spec §8.1): continental routing
/// (europe/americas/asia) for Account-V1 and Match-V5, and platform routing (e.g. euw1, na1)
/// for Summoner-V4 and League-V4. Both are configuration, never hardcoded — a Clarity deployment
/// serving a different platform region only changes these two values.
/// </summary>
public sealed class RiotApiOptions
{
    public required string ApiKey { get; set; }

    public required string PlatformRegion { get; set; }

    public required string ContinentalRegion { get; set; }
}
```

- [ ] **Step 5: Write `RiotApiUnexpectedStatusException.cs`**

```csharp
using System.Net;

namespace Clarity.Ingestion.RiotApi;

/// <summary>
/// Thrown when Riot returns a status code Phase 4 has no modeled outcome for (anything other than
/// 2xx/429/404). Phase 6 (rate limiting/retry) is expected to widen the set of handled statuses;
/// until then, these are treated as genuinely unexpected per the Phase 4 contract.
/// </summary>
public sealed class RiotApiUnexpectedStatusException(HttpStatusCode statusCode, Uri requestUri)
    : Exception($"Riot API returned unexpected status {(int)statusCode} ({statusCode}) for {requestUri}.")
{
    public HttpStatusCode StatusCode { get; } = statusCode;

    public Uri RequestUri { get; } = requestUri;
}
```

- [ ] **Step 6: Build to confirm it compiles**

Run: `dotnet build src/Clarity.Ingestion/Clarity.Ingestion.csproj`
Expected: succeeds (these three files have no dependency on HTTP/JSON yet).

- [ ] **Step 7: Commit**

```bash
git add src/Clarity.Ingestion/RiotApi/RiotApiResult.cs src/Clarity.Ingestion/RiotApi/RiotApiOptions.cs src/Clarity.Ingestion/RiotApi/RiotApiUnexpectedStatusException.cs tests/Clarity.Ingestion.Tests/Clarity.Ingestion.Tests.csproj Clarity.sln
git commit -m "feat(ingestion): add Riot API result type, options, and unexpected-status exception"
```

---

## Task 2: Account-V1 / Summoner-V4 / League-V4 DTOs

**Files:**
- Create: `src/Clarity.Ingestion/RiotApi/Models/AccountDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/SummonerDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/LeagueEntryDto.cs`

**Interfaces:**
- Produces: `AccountDto`, `SummonerDto`, `LeagueEntryDto`, `MiniSeriesDto` — consumed by `IRiotApiClient` (Task 5) and asserted on directly in `RiotApiClientTests` (Task 7).

- [ ] **Step 1: Write `AccountDto.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>Account-V1 by-riot-id response (Spec §8.1) — resolves a Riot ID to a durable PUUID.</summary>
public sealed record AccountDto
{
    public required string Puuid { get; init; }

    public required string GameName { get; init; }

    public required string TagLine { get; init; }
}
```

- [ ] **Step 2: Write `SummonerDto.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>
/// Summoner-V4 by-puuid response (Spec §8.1). Riot has been progressively deprecating the
/// encrypted summoner id / account id fields in favor of puuid as the primary key — they are
/// modeled as nullable here since Riot's migration timeline for fully removing them is not public.
/// </summary>
public sealed record SummonerDto
{
    public string? Id { get; init; }

    public string? AccountId { get; init; }

    public required string Puuid { get; init; }

    public required int ProfileIconId { get; init; }

    public required long RevisionDate { get; init; }

    public required long SummonerLevel { get; init; }
}
```

- [ ] **Step 3: Write `LeagueEntryDto.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>League-V4 entries by-puuid response (Spec §8.1) — one entry per ranked queue.</summary>
public sealed record LeagueEntryDto
{
    public required string LeagueId { get; init; }

    public required string Puuid { get; init; }

    /// <summary>Legacy field kept nullable — being phased out in favor of <see cref="Puuid"/>.</summary>
    public string? SummonerId { get; init; }

    public required string QueueType { get; init; }

    public required string Tier { get; init; }

    /// <summary>Division within the tier: "I", "II", "III", or "IV".</summary>
    public required string Rank { get; init; }

    public required int LeaguePoints { get; init; }

    public required int Wins { get; init; }

    public required int Losses { get; init; }

    public required bool HotStreak { get; init; }

    public required bool Veteran { get; init; }

    public required bool FreshBlood { get; init; }

    public required bool Inactive { get; init; }

    public MiniSeriesDto? MiniSeries { get; init; }
}

public sealed record MiniSeriesDto
{
    public required int Losses { get; init; }

    /// <summary>Per-game result string, e.g. "WNNN" (Win/Not-yet-played/Not-yet-played/Not-yet-played).</summary>
    public required string Progress { get; init; }

    public required int Target { get; init; }

    public required int Wins { get; init; }
}
```

- [ ] **Step 4: Build**

Run: `dotnet build src/Clarity.Ingestion/Clarity.Ingestion.csproj`
Expected: succeeds.

- [ ] **Step 5: Commit**

```bash
git add src/Clarity.Ingestion/RiotApi/Models/AccountDto.cs src/Clarity.Ingestion/RiotApi/Models/SummonerDto.cs src/Clarity.Ingestion/RiotApi/Models/LeagueEntryDto.cs
git commit -m "feat(ingestion): add Account-V1/Summoner-V4/League-V4 DTOs"
```

---

## Task 3: Match-V5 DTOs (metadata, info, participant, challenges, team)

**Files:**
- Create: `src/Clarity.Ingestion/RiotApi/Models/MatchDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/ParticipantDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/PerksDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/ChallengesDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/TeamDto.cs`

**Interfaces:**
- Produces: `MatchDto` (root), consumed by `IRiotApiClient.GetMatchByIdAsync` (Task 5) and asserted on in `RiotApiClientTests` (Task 7) against `Fixtures/match_full.json` (Task 6).

- [ ] **Step 1: Write `MatchDto.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>Match-V5 match-by-id response (Spec §8.1) — full post-game data for all 10 participants.</summary>
public sealed record MatchDto
{
    public required MatchMetadataDto Metadata { get; init; }

    public required MatchInfoDto Info { get; init; }
}

public sealed record MatchMetadataDto
{
    public required string DataVersion { get; init; }

    public required string MatchId { get; init; }

    public required IReadOnlyList<string> Participants { get; init; }
}

public sealed record MatchInfoDto
{
    public string? EndOfGameResult { get; init; }

    public required long GameCreation { get; init; }

    public required long GameDuration { get; init; }

    public long? GameEndTimestamp { get; init; }

    public required long GameId { get; init; }

    public required string GameMode { get; init; }

    public required string GameName { get; init; }

    public required long GameStartTimestamp { get; init; }

    public required string GameType { get; init; }

    public required string GameVersion { get; init; }

    public required int MapId { get; init; }

    public required string PlatformId { get; init; }

    public required int QueueId { get; init; }

    public string? TournamentCode { get; init; }

    public required IReadOnlyList<ParticipantDto> Participants { get; init; }

    public required IReadOnlyList<TeamDto> Teams { get; init; }
}
```

- [ ] **Step 2: Write `ParticipantDto.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>One of the 10 per-match participant records nested in <see cref="MatchInfoDto"/>.</summary>
public sealed record ParticipantDto
{
    public required string Puuid { get; init; }

    public required int ParticipantId { get; init; }

    public string? SummonerId { get; init; }

    /// <summary>Legacy field — Riot ID (<see cref="RiotIdGameName"/>/<see cref="RiotIdTagline"/>) is now authoritative.</summary>
    public string? SummonerName { get; init; }

    public required string RiotIdGameName { get; init; }

    public required string RiotIdTagline { get; init; }

    public required int ChampionId { get; init; }

    public required string ChampionName { get; init; }

    public required int ChampLevel { get; init; }

    public required int TeamId { get; init; }

    public required string TeamPosition { get; init; }

    public required string Lane { get; init; }

    public required string Role { get; init; }

    public required int Kills { get; init; }

    public required int Deaths { get; init; }

    public required int Assists { get; init; }

    public required bool Win { get; init; }

    public required int GoldEarned { get; init; }

    public required int GoldSpent { get; init; }

    public required int TotalMinionsKilled { get; init; }

    public required int NeutralMinionsKilled { get; init; }

    public required int VisionScore { get; init; }

    public required int TotalDamageDealtToChampions { get; init; }

    public required int DamageDealtToBuildings { get; init; }

    public required int DamageDealtToObjectives { get; init; }

    public required int TotalDamageTaken { get; init; }

    public required int Item0 { get; init; }

    public required int Item1 { get; init; }

    public required int Item2 { get; init; }

    public required int Item3 { get; init; }

    public required int Item4 { get; init; }

    public required int Item5 { get; init; }

    public required int Item6 { get; init; }

    public required int Summoner1Id { get; init; }

    public required int Summoner2Id { get; init; }

    public required PerksDto Perks { get; init; }

    public required ChallengesDto Challenges { get; init; }
}
```

- [ ] **Step 3: Write `PerksDto.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi.Models;

public sealed record PerksDto
{
    public required PerkStatsDto StatPerks { get; init; }

    public required IReadOnlyList<PerkStyleDto> Styles { get; init; }
}

public sealed record PerkStatsDto
{
    public required int Offense { get; init; }

    public required int Flex { get; init; }

    public required int Defense { get; init; }
}

public sealed record PerkStyleDto
{
    public required string Description { get; init; }

    public required int Style { get; init; }

    public required IReadOnlyList<PerkStyleSelectionDto> Selections { get; init; }
}

public sealed record PerkStyleSelectionDto
{
    public required int Perk { get; init; }

    public required int Var1 { get; init; }

    public required int Var2 { get; init; }

    public required int Var3 { get; init; }
}
```

- [ ] **Step 4: Write `ChallengesDto.cs`**

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>
/// Match-V5 Challenges block (Spec §8.1: "100+ derived stats"). Modeling all of them is not
/// feasible to keep verified against Riot's live, versioned schema — this covers the
/// well-documented, stable fields Clarity's analysis engine actually needs, and captures every
/// other field Riot sends via <see cref="AdditionalChallenges"/> so an unmodeled field never
/// breaks deserialization or silently drops data.
/// </summary>
public sealed record ChallengesDto
{
    public double Kda { get; init; }

    public double KillParticipation { get; init; }

    public double DamagePerMinute { get; init; }

    public double GoldPerMinute { get; init; }

    public double VisionScorePerMinute { get; init; }

    public int SoloKills { get; init; }

    public double JungleCsBefore10Minutes { get; init; }

    public int LaneMinionsFirst10Minutes { get; init; }

    public int ControlWardsPlaced { get; init; }

    public int WardTakedowns { get; init; }

    public int WardTakedownsBefore20M { get; init; }

    public int TurretPlatesTaken { get; init; }

    public int DragonTakedowns { get; init; }

    public int RiftHeraldTakedowns { get; init; }

    public int BaronTakedowns { get; init; }

    public double TeamDamagePercentage { get; init; }

    public double DamageTakenOnTeamPercentage { get; init; }

    public int SkillshotsHit { get; init; }

    public int SkillshotsDodged { get; init; }

    public int SaveAllyFromDeath { get; init; }

    public int KillAfterHiddenWithAlly { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalChallenges { get; init; }
}
```

- [ ] **Step 5: Write `TeamDto.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi.Models;

public sealed record TeamDto
{
    public required int TeamId { get; init; }

    public required bool Win { get; init; }

    public required IReadOnlyList<BanDto> Bans { get; init; }

    public required ObjectivesDto Objectives { get; init; }
}

public sealed record BanDto
{
    public required int ChampionId { get; init; }

    public required int PickTurn { get; init; }
}

public sealed record ObjectivesDto
{
    public required ObjectiveDto Baron { get; init; }

    public required ObjectiveDto Champion { get; init; }

    public required ObjectiveDto Dragon { get; init; }

    /// <summary>Void Grubs, added as an objective category in the 2024 season (Riot field name "horde").</summary>
    public required ObjectiveDto Horde { get; init; }

    public required ObjectiveDto Inhibitor { get; init; }

    public required ObjectiveDto RiftHerald { get; init; }

    public required ObjectiveDto Tower { get; init; }
}

public sealed record ObjectiveDto
{
    public required bool First { get; init; }

    public required int Kills { get; init; }
}
```

- [ ] **Step 6: Build**

Run: `dotnet build src/Clarity.Ingestion/Clarity.Ingestion.csproj`
Expected: succeeds.

- [ ] **Step 7: Commit**

```bash
git add src/Clarity.Ingestion/RiotApi/Models/MatchDto.cs src/Clarity.Ingestion/RiotApi/Models/ParticipantDto.cs src/Clarity.Ingestion/RiotApi/Models/PerksDto.cs src/Clarity.Ingestion/RiotApi/Models/ChallengesDto.cs src/Clarity.Ingestion/RiotApi/Models/TeamDto.cs
git commit -m "feat(ingestion): add Match-V5 DTOs (metadata, info, participant, challenges, teams)"
```

---

## Task 4: Timeline DTOs and polymorphic event deserialization

**Files:**
- Create: `src/Clarity.Ingestion/RiotApi/Models/MatchTimelineDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/FrameDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/ParticipantFrameDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/Events/GameEventDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/Events/ChampionKillEventDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/Events/WardPlacedEventDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/Events/WardKillEventDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/Events/EliteMonsterKillEventDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/Events/BuildingKillEventDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/Events/ItemPurchasedEventDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/Events/SkillLevelUpEventDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/Events/LevelUpEventDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Models/Events/UnknownGameEventDto.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Json/GameEventDtoJsonConverter.cs`
- Create: `src/Clarity.Ingestion/RiotApi/Json/RiotApiJsonOptions.cs`

**Interfaces:**
- Produces: `MatchTimelineDto` (root), `GameEventDto` (polymorphic base) and its 8 derived types + `UnknownGameEventDto`, `RiotApiJsonOptions.Default` (a `JsonSerializerOptions` singleton with the converter registered, camelCase naming, case-insensitive matching).
- Consumes (from Task 1): none directly. Consumed by: `IRiotApiClient.GetMatchTimelineByIdAsync` (Task 5), `RiotApiClient.GetAsync<T>` (Task 5, via `RiotApiJsonOptions.Default`), and `RiotApiClientTests` (Task 7).

- [ ] **Step 1: Write `Events/GameEventDto.cs` (polymorphic base)**

```csharp
namespace Clarity.Ingestion.RiotApi.Models.Events;

/// <summary>
/// Base type for a single Timeline-V5 event (Spec §8.1). Deserialization is handled entirely by
/// <see cref="Json.GameEventDtoJsonConverter"/>, which switches on the "type" discriminator field
/// and falls back to <see cref="UnknownGameEventDto"/> for any type not explicitly modeled —
/// deserializing an event stream must never throw just because Riot ships a new event type.
/// </summary>
public abstract record GameEventDto
{
    public required long Timestamp { get; init; }

    public required string Type { get; init; }
}
```

- [ ] **Step 2: Write the 8 derived event DTOs**

`Events/ChampionKillEventDto.cs`:
```csharp
namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record ChampionKillEventDto : GameEventDto
{
    public required int KillerId { get; init; }

    public required int VictimId { get; init; }

    public required IReadOnlyList<int> AssistingParticipantIds { get; init; }

    public required int X { get; init; }

    public required int Y { get; init; }

    public required int Bounty { get; init; }

    public required int KillStreakLength { get; init; }

    public int ShutdownBounty { get; init; }
}
```

`Events/WardPlacedEventDto.cs`:
```csharp
namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record WardPlacedEventDto : GameEventDto
{
    public required string WardType { get; init; }

    public required int CreatorId { get; init; }
}
```

`Events/WardKillEventDto.cs`:
```csharp
namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record WardKillEventDto : GameEventDto
{
    public required string WardType { get; init; }

    public required int KillerId { get; init; }
}
```

`Events/EliteMonsterKillEventDto.cs`:
```csharp
namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record EliteMonsterKillEventDto : GameEventDto
{
    public required int KillerId { get; init; }

    public required int KillerTeamId { get; init; }

    public required string MonsterType { get; init; }

    public string? MonsterSubType { get; init; }

    public int Bounty { get; init; }

    public required IReadOnlyList<int> AssistingParticipantIds { get; init; }

    public required int X { get; init; }

    public required int Y { get; init; }
}
```

`Events/BuildingKillEventDto.cs`:
```csharp
namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record BuildingKillEventDto : GameEventDto
{
    public required int TeamId { get; init; }

    public required string BuildingType { get; init; }

    public required string LaneType { get; init; }

    public string? TowerType { get; init; }

    public required int KillerId { get; init; }

    public required IReadOnlyList<int> AssistingParticipantIds { get; init; }

    public required int X { get; init; }

    public required int Y { get; init; }
}
```

`Events/ItemPurchasedEventDto.cs`:
```csharp
namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record ItemPurchasedEventDto : GameEventDto
{
    public required int ParticipantId { get; init; }

    public required int ItemId { get; init; }
}
```

`Events/SkillLevelUpEventDto.cs`:
```csharp
namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record SkillLevelUpEventDto : GameEventDto
{
    public required int ParticipantId { get; init; }

    public required int SkillSlot { get; init; }

    public required string LevelUpType { get; init; }
}
```

`Events/LevelUpEventDto.cs`:
```csharp
namespace Clarity.Ingestion.RiotApi.Models.Events;

public sealed record LevelUpEventDto : GameEventDto
{
    public required int ParticipantId { get; init; }

    public required int Level { get; init; }
}
```

`Events/UnknownGameEventDto.cs`:
```csharp
using System.Text.Json;

namespace Clarity.Ingestion.RiotApi.Models.Events;

/// <summary>
/// Fallback for any Timeline-V5 event type not explicitly modeled. Holds every raw field Riot
/// sent so callers can still inspect an unrecognized event without the converter throwing.
/// </summary>
public sealed record UnknownGameEventDto : GameEventDto
{
    public required IReadOnlyDictionary<string, JsonElement> RawProperties { get; init; }
}
```

- [ ] **Step 3: Write `Json/GameEventDtoJsonConverter.cs`**

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Clarity.Ingestion.RiotApi.Models.Events;

namespace Clarity.Ingestion.RiotApi.Json;

/// <summary>
/// Reads the "type" discriminator on a Timeline-V5 event and deserializes into the matching
/// derived DTO, or <see cref="UnknownGameEventDto"/> if the type isn't one Clarity models yet.
/// Registered only for the exact <see cref="GameEventDto"/> type, so deserializing a concrete
/// derived type (e.g. ChampionKillEventDto) inside this converter does not recurse back into it.
/// </summary>
public sealed class GameEventDtoJsonConverter : JsonConverter<GameEventDto>
{
    public override GameEventDto Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        var type = root.TryGetProperty("type", out var typeProperty) ? typeProperty.GetString() : null;
        var rawJson = root.GetRawText();

        return type switch
        {
            "CHAMPION_KILL" => Deserialize<ChampionKillEventDto>(rawJson, options),
            "WARD_PLACED" => Deserialize<WardPlacedEventDto>(rawJson, options),
            "WARD_KILL" => Deserialize<WardKillEventDto>(rawJson, options),
            "ELITE_MONSTER_KILL" => Deserialize<EliteMonsterKillEventDto>(rawJson, options),
            "BUILDING_KILL" => Deserialize<BuildingKillEventDto>(rawJson, options),
            "ITEM_PURCHASED" => Deserialize<ItemPurchasedEventDto>(rawJson, options),
            "SKILL_LEVEL_UP" => Deserialize<SkillLevelUpEventDto>(rawJson, options),
            "LEVEL_UP" => Deserialize<LevelUpEventDto>(rawJson, options),
            _ => ReadUnknown(root, type),
        };
    }

    public override void Write(Utf8JsonWriter writer, GameEventDto value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value, value.GetType(), options);

    private static T Deserialize<T>(string rawJson, JsonSerializerOptions options)
        where T : GameEventDto
        => JsonSerializer.Deserialize<T>(rawJson, options)
           ?? throw new JsonException($"Timeline event of type {typeof(T).Name} deserialized to null.");

    private static UnknownGameEventDto ReadUnknown(JsonElement root, string? type)
    {
        var rawProperties = new Dictionary<string, JsonElement>();
        foreach (var property in root.EnumerateObject())
        {
            rawProperties[property.Name] = property.Value.Clone();
        }

        return new UnknownGameEventDto
        {
            Timestamp = root.TryGetProperty("timestamp", out var timestampProperty) ? timestampProperty.GetInt64() : 0,
            Type = type ?? "UNKNOWN",
            RawProperties = rawProperties,
        };
    }
}
```

- [ ] **Step 4: Write `Json/RiotApiJsonOptions.cs`**

```csharp
using System.Text.Json;
using Clarity.Ingestion.RiotApi.Models.Events;

namespace Clarity.Ingestion.RiotApi.Json;

/// <summary>Shared serializer configuration for all Riot API responses — reused by the real client and by tests deserializing fixtures directly.</summary>
public static class RiotApiJsonOptions
{
    public static readonly JsonSerializerOptions Default = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };
        options.Converters.Add(new GameEventDtoJsonConverter());
        return options;
    }
}
```

- [ ] **Step 5: Write `ParticipantFrameDto.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi.Models;

public sealed record ParticipantFrameDto
{
    public required int ParticipantId { get; init; }

    public required PositionDto Position { get; init; }

    public required int CurrentGold { get; init; }

    public required int TotalGold { get; init; }

    public required int Level { get; init; }

    public required int Xp { get; init; }

    public required int MinionsKilled { get; init; }

    public required int JungleMinionsKilled { get; init; }

    public required int TimeEnemySpentControlled { get; init; }

    public required DamageStatsDto DamageStats { get; init; }

    public required ChampionStatsDto ChampionStats { get; init; }
}

public sealed record PositionDto
{
    public required int X { get; init; }

    public required int Y { get; init; }
}

public sealed record DamageStatsDto
{
    public required int TotalDamageDone { get; init; }

    public required int TotalDamageDoneToChampions { get; init; }

    public required int TotalDamageTaken { get; init; }
}

public sealed record ChampionStatsDto
{
    public required int Health { get; init; }

    public required int HealthMax { get; init; }

    public required int Armor { get; init; }

    public required int MagicResist { get; init; }

    public required int AttackDamage { get; init; }

    public required int AbilityPower { get; init; }

    public required int MoveSpeed { get; init; }
}
```

- [ ] **Step 6: Write `FrameDto.cs`**

```csharp
using Clarity.Ingestion.RiotApi.Models.Events;

namespace Clarity.Ingestion.RiotApi.Models;

public sealed record FrameDto
{
    public required long Timestamp { get; init; }

    /// <summary>Keyed by participant id as a string ("1".."10"), matching Riot's raw JSON object keys.</summary>
    public required IReadOnlyDictionary<string, ParticipantFrameDto> ParticipantFrames { get; init; }

    public required IReadOnlyList<GameEventDto> Events { get; init; }
}
```

- [ ] **Step 7: Write `MatchTimelineDto.cs`**

```csharp
namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>Match-V5 timeline-by-id response (Spec §8.1) — per-minute frames plus a discrete event stream.</summary>
public sealed record MatchTimelineDto
{
    public required TimelineMetadataDto Metadata { get; init; }

    public required TimelineInfoDto Info { get; init; }
}

public sealed record TimelineMetadataDto
{
    public required string DataVersion { get; init; }

    public required string MatchId { get; init; }

    public required IReadOnlyList<string> Participants { get; init; }
}

public sealed record TimelineInfoDto
{
    public required long FrameInterval { get; init; }

    public required long GameId { get; init; }

    public required IReadOnlyList<TimelineParticipantDto> Participants { get; init; }

    public required IReadOnlyList<FrameDto> Frames { get; init; }
}

public sealed record TimelineParticipantDto
{
    public required int ParticipantId { get; init; }

    public required string Puuid { get; init; }
}
```

- [ ] **Step 8: Build**

Run: `dotnet build src/Clarity.Ingestion/Clarity.Ingestion.csproj`
Expected: succeeds. (`ChampionKillEventDto` and siblings compile because `System.Text.Json` ships in the net9.0 shared framework — no extra package reference needed yet.)

- [ ] **Step 9: Commit**

```bash
git add src/Clarity.Ingestion/RiotApi/Models/MatchTimelineDto.cs src/Clarity.Ingestion/RiotApi/Models/FrameDto.cs src/Clarity.Ingestion/RiotApi/Models/ParticipantFrameDto.cs src/Clarity.Ingestion/RiotApi/Models/Events/ src/Clarity.Ingestion/RiotApi/Json/
git commit -m "feat(ingestion): add Timeline-V5 DTOs and polymorphic event deserialization"
```

---

## Task 5: IRiotApiClient, RiotApiClient, and DI wiring

**Files:**
- Modify: `src/Clarity.Ingestion/Clarity.Ingestion.csproj` (add `Microsoft.Extensions.Http` package reference)
- Create: `src/Clarity.Ingestion/RiotApi/IRiotApiClient.cs`
- Create: `src/Clarity.Ingestion/RiotApi/RiotApiClient.cs`
- Create: `src/Clarity.Ingestion/RiotApi/ServiceCollectionExtensions.cs`
- Delete: `src/Clarity.Ingestion/Class1.cs` (scaffolded placeholder, no longer needed)

**Interfaces:**
- Consumes (from Task 1): `RiotApiResult<T>`, `RiotApiOptions`, `RiotApiUnexpectedStatusException`.
- Consumes (from Task 2/3/4): `AccountDto`, `SummonerDto`, `LeagueEntryDto`, `MatchDto`, `MatchTimelineDto`, `RiotApiJsonOptions.Default`.
- Produces: `IRiotApiClient` with 6 methods (signatures below) — consumed by `RiotApiClientTests` (Task 7) and by every later phase that ingests Riot data.
- Produces: `RiotApiClient.HttpClientName = "RiotApi"` (public const), the exact name registered with `IHttpClientFactory` — consumed by `ServiceCollectionExtensions` (this task) and by tests wiring a fake `IHttpClientFactory` (Task 6).

- [ ] **Step 1: Add the `Microsoft.Extensions.Http` package reference**

Edit `src/Clarity.Ingestion/Clarity.Ingestion.csproj`, adding an `ItemGroup` with the package:

```xml
  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.Http" Version="9.0.0" />
  </ItemGroup>
```

(Keep the existing `ProjectReference` items to `Clarity.Domain` and `Clarity.Persistence` untouched.)

- [ ] **Step 2: Delete `Class1.cs`**

Run: `git rm src/Clarity.Ingestion/Class1.cs`

- [ ] **Step 3: Write `IRiotApiClient.cs`**

```csharp
using Clarity.Ingestion.RiotApi.Models;

namespace Clarity.Ingestion.RiotApi;

/// <summary>
/// Typed client for the five Riot endpoints marked FEASIBLE in Project Spec §8.1. No rate
/// limiting, retry, or persistence here — that's Phase 6. Every method reports success/429/404/
/// parse-error via <see cref="RiotApiResult{T}"/> instead of throwing for those expected outcomes.
/// </summary>
public interface IRiotApiClient
{
    Task<RiotApiResult<AccountDto>> GetAccountByRiotIdAsync(
        string gameName, string tagLine, CancellationToken cancellationToken = default);

    Task<RiotApiResult<SummonerDto>> GetSummonerByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default);

    Task<RiotApiResult<IReadOnlyList<LeagueEntryDto>>> GetLeagueEntriesByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default);

    Task<RiotApiResult<IReadOnlyList<string>>> GetMatchIdsByPuuidAsync(
        string puuid, int count = 20, int start = 0, CancellationToken cancellationToken = default);

    Task<RiotApiResult<MatchDto>> GetMatchByIdAsync(
        string matchId, CancellationToken cancellationToken = default);

    Task<RiotApiResult<MatchTimelineDto>> GetMatchTimelineByIdAsync(
        string matchId, CancellationToken cancellationToken = default);
}
```

- [ ] **Step 4: Write `RiotApiClient.cs`**

```csharp
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Clarity.Ingestion.RiotApi.Json;
using Clarity.Ingestion.RiotApi.Models;
using Microsoft.Extensions.Options;

namespace Clarity.Ingestion.RiotApi;

public sealed class RiotApiClient : IRiotApiClient
{
    public const string HttpClientName = "RiotApi";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly RiotApiOptions _options;

    public RiotApiClient(IHttpClientFactory httpClientFactory, IOptions<RiotApiOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
    }

    public Task<RiotApiResult<AccountDto>> GetAccountByRiotIdAsync(
        string gameName, string tagLine, CancellationToken cancellationToken = default)
    {
        var uri = BuildContinentalUri(
            $"/riot/account/v1/accounts/by-riot-id/{Uri.EscapeDataString(gameName)}/{Uri.EscapeDataString(tagLine)}");
        return GetAsync<AccountDto>(uri, cancellationToken);
    }

    public Task<RiotApiResult<SummonerDto>> GetSummonerByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default)
    {
        var uri = BuildPlatformUri($"/lol/summoner/v4/summoners/by-puuid/{Uri.EscapeDataString(puuid)}");
        return GetAsync<SummonerDto>(uri, cancellationToken);
    }

    public Task<RiotApiResult<IReadOnlyList<LeagueEntryDto>>> GetLeagueEntriesByPuuidAsync(
        string puuid, CancellationToken cancellationToken = default)
    {
        var uri = BuildPlatformUri($"/lol/league/v4/entries/by-puuid/{Uri.EscapeDataString(puuid)}");
        return GetAsync<IReadOnlyList<LeagueEntryDto>>(uri, cancellationToken);
    }

    public Task<RiotApiResult<IReadOnlyList<string>>> GetMatchIdsByPuuidAsync(
        string puuid, int count = 20, int start = 0, CancellationToken cancellationToken = default)
    {
        var uri = BuildContinentalUri(
            $"/lol/match/v5/matches/by-puuid/{Uri.EscapeDataString(puuid)}/ids?start={start}&count={count}");
        return GetAsync<IReadOnlyList<string>>(uri, cancellationToken);
    }

    public Task<RiotApiResult<MatchDto>> GetMatchByIdAsync(
        string matchId, CancellationToken cancellationToken = default)
    {
        var uri = BuildContinentalUri($"/lol/match/v5/matches/{Uri.EscapeDataString(matchId)}");
        return GetAsync<MatchDto>(uri, cancellationToken);
    }

    public Task<RiotApiResult<MatchTimelineDto>> GetMatchTimelineByIdAsync(
        string matchId, CancellationToken cancellationToken = default)
    {
        var uri = BuildContinentalUri($"/lol/match/v5/matches/{Uri.EscapeDataString(matchId)}/timeline");
        return GetAsync<MatchTimelineDto>(uri, cancellationToken);
    }

    private Uri BuildPlatformUri(string pathAndQuery)
        => new($"https://{_options.PlatformRegion}.api.riotgames.com{pathAndQuery}");

    private Uri BuildContinentalUri(string pathAndQuery)
        => new($"https://{_options.ContinentalRegion}.api.riotgames.com{pathAndQuery}");

    private async Task<RiotApiResult<T>> GetAsync<T>(Uri requestUri, CancellationToken cancellationToken)
    {
        var httpClient = _httpClientFactory.CreateClient(HttpClientName);

        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.TryAddWithoutValidation("X-Riot-Token", _options.ApiKey);

        using var response = await httpClient.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return new RiotApiResult<T>.RateLimited(response.Headers.RetryAfter?.Delta);
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new RiotApiResult<T>.NotFound();
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new RiotApiUnexpectedStatusException(response.StatusCode, requestUri);
        }

        try
        {
            var value = await response.Content.ReadFromJsonAsync<T>(RiotApiJsonOptions.Default, cancellationToken);
            return value is null
                ? new RiotApiResult<T>.ParseError("Response body deserialized to null.")
                : new RiotApiResult<T>.Success(value);
        }
        catch (JsonException ex)
        {
            return new RiotApiResult<T>.ParseError(ex.Message);
        }
    }
}
```

- [ ] **Step 5: Write `ServiceCollectionExtensions.cs`**

```csharp
using Microsoft.Extensions.DependencyInjection;

namespace Clarity.Ingestion.RiotApi;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IRiotApiClient"/> and its named <see cref="System.Net.Http.HttpClient"/> ("RiotApi"). No rate limiting/retry policy attached here — Phase 6 scope.</summary>
    public static IServiceCollection AddRiotApiClient(
        this IServiceCollection services, Action<RiotApiOptions> configureOptions)
    {
        services.Configure(configureOptions);
        services.AddHttpClient(RiotApiClient.HttpClientName);
        services.AddTransient<IRiotApiClient, RiotApiClient>();
        return services;
    }
}
```

- [ ] **Step 6: Build**

Run: `dotnet build Clarity.sln`
Expected: succeeds — this pulls in `Clarity.Api` and `Clarity.Worker` too since they reference `Clarity.Ingestion`; confirm neither breaks.

- [ ] **Step 7: Commit**

```bash
git add src/Clarity.Ingestion/Clarity.Ingestion.csproj src/Clarity.Ingestion/RiotApi/IRiotApiClient.cs src/Clarity.Ingestion/RiotApi/RiotApiClient.cs src/Clarity.Ingestion/RiotApi/ServiceCollectionExtensions.cs
git rm src/Clarity.Ingestion/Class1.cs
git commit -m "feat(ingestion): add IRiotApiClient/RiotApiClient and DI registration"
```

---

## Task 6: Test fixtures and fake HTTP infrastructure

**Files:**
- Create: `tests/Clarity.Ingestion.Tests/Fixtures/account_lookup.json`
- Create: `tests/Clarity.Ingestion.Tests/Fixtures/match_full.json`
- Create: `tests/Clarity.Ingestion.Tests/Fixtures/timeline_full.json`
- Create: `tests/Clarity.Ingestion.Tests/Fixtures/error_429.json`
- Create: `tests/Clarity.Ingestion.Tests/Fixtures/error_404.json`
- Create: `tests/Clarity.Ingestion.Tests/Fixtures/match_malformed.json`
- Create: `tests/Clarity.Ingestion.Tests/Fakes/FixtureHttpMessageHandler.cs`
- Create: `tests/Clarity.Ingestion.Tests/Fakes/SingleClientHttpClientFactory.cs`
- Modify: `tests/Clarity.Ingestion.Tests/Clarity.Ingestion.Tests.csproj` (copy fixtures to output)

**Interfaces:**
- Produces: `FixtureHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)`, `SingleClientHttpClientFactory(HttpClient client) : IHttpClientFactory` — consumed by `RiotApiClientTests` (Task 7).
- Produces fixture files whose exact field values `RiotApiClientTests` (Task 7) asserts against — every value listed below must match exactly between this task and Task 7.

- [ ] **Step 1: Add fixture copy-to-output to the csproj**

Edit `tests/Clarity.Ingestion.Tests/Clarity.Ingestion.Tests.csproj`, adding:

```xml
  <ItemGroup>
    <Content Include="Fixtures\**\*.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </Content>
  </ItemGroup>
```

- [ ] **Step 2: Write `Fixtures/account_lookup.json`**

```json
{
  "puuid": "zX8dQeE4l3rK9wYtN2pV7sB1cF6hJ0mQ-uT5aG3iR8oL4nW9xC2vB7yD1kS6fH0e",
  "gameName": "Faded Sky",
  "tagLine": "NA1"
}
```

- [ ] **Step 3: Write `Fixtures/error_429.json`**

```json
{
  "status": {
    "message": "Rate limit exceeded",
    "status_code": 429
  }
}
```

- [ ] **Step 4: Write `Fixtures/error_404.json`**

```json
{
  "status": {
    "message": "Data not found - match not found",
    "status_code": 404
  }
}
```

- [ ] **Step 5: Write `Fixtures/match_malformed.json`**

```json
{
  "metadata": {
    "dataVersion": "2",
    "matchId": "NA1_4901234567",
    "participants": ["zX8dQeE4l3rK9wYtN2pV7sB1cF6hJ0mQ"
  "info": {
    "gameId": 4901234567,
```

(Deliberately truncated/unbalanced — must fail JSON parsing, triggering the `ParseError` path.)

- [ ] **Step 6: Write `Fixtures/match_full.json`**

A single participant (index 0, `participantId: 1`) and a second (index 1, `participantId: 2`) filled out fully; participants 3–10 repeat participant 2's shape with incremented `participantId`/`puuid` suffix (any script/editor loop is fine — the fields must be present and internally consistent, e.g. `teamId` 100 for participants 1–5 and 200 for 6–10). Two teams (100 losing, 200 winning). Exact values the test in Task 7 will assert on:

```json
{
  "metadata": {
    "dataVersion": "2",
    "matchId": "NA1_4901234567",
    "participants": [
      "puuid-p1", "puuid-p2", "puuid-p3", "puuid-p4", "puuid-p5",
      "puuid-p6", "puuid-p7", "puuid-p8", "puuid-p9", "puuid-p10"
    ]
  },
  "info": {
    "endOfGameResult": "GameComplete",
    "gameCreation": 1732300800000,
    "gameDuration": 1847,
    "gameEndTimestamp": 1732302647000,
    "gameId": 4901234567,
    "gameMode": "CLASSIC",
    "gameName": "teambuilder-match-4901234567",
    "gameStartTimestamp": 1732300815000,
    "gameType": "MATCHED_GAME",
    "gameVersion": "14.23.601.1234",
    "mapId": 11,
    "platformId": "NA1",
    "queueId": 420,
    "tournamentCode": "",
    "participants": [
      {
        "puuid": "puuid-p1",
        "participantId": 1,
        "summonerId": "summoner-id-p1",
        "summonerName": "",
        "riotIdGameName": "Faded Sky",
        "riotIdTagline": "NA1",
        "championId": 238,
        "championName": "Zed",
        "champLevel": 18,
        "teamId": 100,
        "teamPosition": "MIDDLE",
        "lane": "MIDDLE",
        "role": "SOLO",
        "kills": 9,
        "deaths": 3,
        "assists": 6,
        "win": false,
        "goldEarned": 14250,
        "goldSpent": 13800,
        "totalMinionsKilled": 187,
        "neutralMinionsKilled": 4,
        "visionScore": 22,
        "totalDamageDealtToChampions": 24310,
        "damageDealtToBuildings": 3120,
        "damageDealtToObjectives": 3980,
        "totalDamageTaken": 18760,
        "item0": 6691, "item1": 3142, "item2": 3814, "item3": 3111, "item4": 1055, "item5": 3363, "item6": 3364,
        "summoner1Id": 4,
        "summoner2Id": 14,
        "perks": {
          "statPerks": { "offense": 5008, "flex": 5008, "defense": 5001 },
          "styles": [
            {
              "description": "primaryStyle",
              "style": 8100,
              "selections": [
                { "perk": 8112, "var1": 1245, "var2": 0, "var3": 0 },
                { "perk": 8126, "var1": 1080, "var2": 0, "var3": 0 }
              ]
            },
            {
              "description": "subStyle",
              "style": 8000,
              "selections": [
                { "perk": 8009, "var1": 4200, "var2": 0, "var3": 0 }
              ]
            }
          ]
        },
        "challenges": {
          "kda": 5.0,
          "killParticipation": 0.62,
          "damagePerMinute": 789.9,
          "goldPerMinute": 462.8,
          "visionScorePerMinute": 0.71,
          "soloKills": 3,
          "jungleCsBefore10Minutes": 0.0,
          "laneMinionsFirst10Minutes": 78,
          "controlWardsPlaced": 4,
          "wardTakedowns": 6,
          "wardTakedownsBefore20M": 3,
          "turretPlatesTaken": 2,
          "dragonTakedowns": 1,
          "riftHeraldTakedowns": 0,
          "baronTakedowns": 1,
          "teamDamagePercentage": 0.31,
          "damageTakenOnTeamPercentage": 0.18,
          "skillshotsHit": 41,
          "skillshotsDodged": 12,
          "saveAllyFromDeath": 0,
          "killAfterHiddenWithAlly": 2,
          "highestChampionDamage": true,
          "hadAfkTeammate": 0
        }
      },
      {
        "puuid": "puuid-p2",
        "participantId": 2,
        "summonerId": "summoner-id-p2",
        "summonerName": "",
        "riotIdGameName": "Second Player",
        "riotIdTagline": "NA1",
        "championId": 64,
        "championName": "LeeSin",
        "champLevel": 16,
        "teamId": 100,
        "teamPosition": "JUNGLE",
        "lane": "JUNGLE",
        "role": "NONE",
        "kills": 4,
        "deaths": 5,
        "assists": 11,
        "win": false,
        "goldEarned": 10820,
        "goldSpent": 10200,
        "totalMinionsKilled": 44,
        "neutralMinionsKilled": 132,
        "visionScore": 34,
        "totalDamageDealtToChampions": 14200,
        "damageDealtToBuildings": 1420,
        "damageDealtToObjectives": 9840,
        "totalDamageTaken": 26400,
        "item0": 6630, "item1": 3071, "item2": 1400, "item3": 3047, "item4": 0, "item5": 0, "item6": 3364,
        "summoner1Id": 11,
        "summoner2Id": 4,
        "perks": {
          "statPerks": { "offense": 5005, "flex": 5008, "defense": 5002 },
          "styles": [
            { "description": "primaryStyle", "style": 8000, "selections": [ { "perk": 8010, "var1": 1000, "var2": 0, "var3": 0 } ] },
            { "description": "subStyle", "style": 8400, "selections": [ { "perk": 8446, "var1": 300, "var2": 0, "var3": 0 } ] }
          ]
        },
        "challenges": {
          "kda": 3.0,
          "killParticipation": 0.68,
          "damagePerMinute": 461.2,
          "goldPerMinute": 351.5,
          "visionScorePerMinute": 1.1,
          "soloKills": 0,
          "jungleCsBefore10Minutes": 42.0,
          "laneMinionsFirst10Minutes": 2,
          "controlWardsPlaced": 7,
          "wardTakedowns": 9,
          "wardTakedownsBefore20M": 5,
          "turretPlatesTaken": 0,
          "dragonTakedowns": 1,
          "riftHeraldTakedowns": 1,
          "baronTakedowns": 1,
          "teamDamagePercentage": 0.18,
          "damageTakenOnTeamPercentage": 0.24,
          "skillshotsHit": 8,
          "skillshotsDodged": 3,
          "saveAllyFromDeath": 2,
          "killAfterHiddenWithAlly": 0
        }
      }
    ],
    "teams": [
      {
        "teamId": 100,
        "win": false,
        "bans": [ { "championId": 122, "pickTurn": 1 }, { "championId": 875, "pickTurn": 2 } ],
        "objectives": {
          "baron": { "first": true, "kills": 1 },
          "champion": { "first": true, "kills": 13 },
          "dragon": { "first": true, "kills": 2 },
          "horde": { "first": true, "kills": 4 },
          "inhibitor": { "first": false, "kills": 0 },
          "riftHerald": { "first": false, "kills": 1 },
          "tower": { "first": true, "kills": 4 }
        }
      },
      {
        "teamId": 200,
        "win": true,
        "bans": [ { "championId": 24, "pickTurn": 1 }, { "championId": 39, "pickTurn": 2 } ],
        "objectives": {
          "baron": { "first": false, "kills": 0 },
          "champion": { "first": false, "kills": 24 },
          "dragon": { "first": false, "kills": 2 },
          "horde": { "first": false, "kills": 2 },
          "inhibitor": { "first": true, "kills": 2 },
          "riftHerald": { "first": true, "kills": 1 },
          "tower": { "first": false, "kills": 9 }
        }
      }
    ]
  }
}
```

The remaining 8 participants (indices 2–9, `participantId` 3–10, `puuid` `puuid-p3`..`puuid-p10`) must be added following the exact same shape as participant 2 (only `puuid`, `participantId`, `teamId` (100 for 3–5, 200 for 6–10), `riotIdGameName`, and stat numbers need to vary) so `Info.Participants.Count == 10` and `Info.Teams[0].Bans.Count == 2` hold.

- [ ] **Step 7: Write `Fixtures/timeline_full.json`**

Two frames. Frame 1 contains one instance of each of the 8 modeled event types; frame 2 contains one deliberately unmodeled event type (`OBJECTIVE_BOUNTY_PRESTART`) to exercise the `UnknownGameEventDto` fallback. `participantFrames` only needs entries for participants "1" and "2" (not all 10) — nothing in Task 7 asserts on the rest.

```json
{
  "metadata": {
    "dataVersion": "2",
    "matchId": "NA1_4901234567",
    "participants": ["puuid-p1", "puuid-p2"]
  },
  "info": {
    "frameInterval": 60000,
    "gameId": 4901234567,
    "participants": [
      { "participantId": 1, "puuid": "puuid-p1" },
      { "participantId": 2, "puuid": "puuid-p2" }
    ],
    "frames": [
      {
        "timestamp": 600000,
        "participantFrames": {
          "1": {
            "participantId": 1,
            "position": { "x": 5230, "y": 8760 },
            "currentGold": 1450,
            "totalGold": 3200,
            "level": 6,
            "xp": 2890,
            "minionsKilled": 62,
            "jungleMinionsKilled": 0,
            "timeEnemySpentControlled": 0,
            "damageStats": { "totalDamageDone": 4200, "totalDamageDoneToChampions": 1100, "totalDamageTaken": 2300 },
            "championStats": { "health": 1450, "healthMax": 1450, "armor": 62, "magicResist": 34, "attackDamage": 95, "abilityPower": 20, "moveSpeed": 340 }
          },
          "2": {
            "participantId": 2,
            "position": { "x": 4100, "y": 6200 },
            "currentGold": 900,
            "totalGold": 2600,
            "level": 5,
            "xp": 2100,
            "minionsKilled": 8,
            "jungleMinionsKilled": 41,
            "timeEnemySpentControlled": 1200,
            "damageStats": { "totalDamageDone": 3600, "totalDamageDoneToChampions": 800, "totalDamageTaken": 3100 },
            "championStats": { "health": 1680, "healthMax": 1680, "armor": 70, "magicResist": 38, "attackDamage": 102, "abilityPower": 0, "moveSpeed": 355 }
          }
        },
        "events": [
          { "type": "CHAMPION_KILL", "timestamp": 598200, "killerId": 1, "victimId": 2, "assistingParticipantIds": [3], "x": 5100, "y": 8900, "bounty": 300, "killStreakLength": 2, "shutdownBounty": 0 },
          { "type": "WARD_PLACED", "timestamp": 610000, "wardType": "YELLOW_TRINKET", "creatorId": 2 },
          { "type": "WARD_KILL", "timestamp": 615000, "wardType": "CONTROL_WARD", "killerId": 1 },
          { "type": "ELITE_MONSTER_KILL", "timestamp": 620000, "killerId": 2, "killerTeamId": 100, "monsterType": "DRAGON", "monsterSubType": "FIRE_DRAGON", "bounty": 25, "assistingParticipantIds": [1, 3], "x": 9800, "y": 4200 },
          { "type": "BUILDING_KILL", "timestamp": 630000, "teamId": 200, "buildingType": "TOWER_BUILDING", "laneType": "MID_LANE", "towerType": "OUTER_TURRET", "killerId": 1, "assistingParticipantIds": [], "x": 5825, "y": 6968 },
          { "type": "ITEM_PURCHASED", "timestamp": 635000, "participantId": 1, "itemId": 3142 },
          { "type": "SKILL_LEVEL_UP", "timestamp": 640000, "participantId": 1, "skillSlot": 2, "levelUpType": "NORMAL" },
          { "type": "LEVEL_UP", "timestamp": 645000, "participantId": 2, "level": 6 }
        ]
      },
      {
        "timestamp": 660000,
        "participantFrames": {
          "1": {
            "participantId": 1,
            "position": { "x": 5400, "y": 9000 },
            "currentGold": 1800,
            "totalGold": 3900,
            "level": 7,
            "xp": 3600,
            "minionsKilled": 74,
            "jungleMinionsKilled": 0,
            "timeEnemySpentControlled": 0,
            "damageStats": { "totalDamageDone": 5100, "totalDamageDoneToChampions": 1600, "totalDamageTaken": 2800 },
            "championStats": { "health": 1520, "healthMax": 1520, "armor": 65, "magicResist": 36, "attackDamage": 101, "abilityPower": 20, "moveSpeed": 340 }
          },
          "2": {
            "participantId": 2,
            "position": { "x": 4300, "y": 6400 },
            "currentGold": 1100,
            "totalGold": 3000,
            "level": 6,
            "xp": 2700,
            "minionsKilled": 9,
            "jungleMinionsKilled": 53,
            "timeEnemySpentControlled": 1200,
            "damageStats": { "totalDamageDone": 4200, "totalDamageDoneToChampions": 950, "totalDamageTaken": 3600 },
            "championStats": { "health": 1750, "healthMax": 1750, "armor": 74, "magicResist": 40, "attackDamage": 108, "abilityPower": 0, "moveSpeed": 355 }
          }
        },
        "events": [
          { "type": "OBJECTIVE_BOUNTY_PRESTART", "timestamp": 662000, "actualStartTime": 662000, "teamId": 100 }
        ]
      }
    ]
  }
}
```

- [ ] **Step 8: Write `Fakes/FixtureHttpMessageHandler.cs`**

```csharp
namespace Clarity.Ingestion.Tests.Fakes;

/// <summary>Routes every request through a caller-supplied responder — never touches the network.</summary>
internal sealed class FixtureHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(responder(request));
}
```

- [ ] **Step 9: Write `Fakes/SingleClientHttpClientFactory.cs`**

```csharp
namespace Clarity.Ingestion.Tests.Fakes;

/// <summary>Minimal IHttpClientFactory that always hands back the same pre-wired HttpClient, regardless of the requested name.</summary>
internal sealed class SingleClientHttpClientFactory(HttpClient client) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => client;
}
```

- [ ] **Step 10: Build the test project**

Run: `dotnet build tests/Clarity.Ingestion.Tests/Clarity.Ingestion.Tests.csproj`
Expected: succeeds (fakes compile; fixtures are just content files, not compiled).

- [ ] **Step 11: Commit**

```bash
git add tests/Clarity.Ingestion.Tests/
git commit -m "test(ingestion): add Riot API fixtures and fake HTTP infrastructure"
```

---

## Task 7: RiotApiClientTests — full contract coverage

**Files:**
- Create: `tests/Clarity.Ingestion.Tests/RiotApiClientTests.cs`

**Interfaces:**
- Consumes everything from Tasks 1–6.

- [ ] **Step 1: Write `RiotApiClientTests.cs`**

```csharp
using System.Net;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.RiotApi.Models.Events;
using Clarity.Ingestion.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace Clarity.Ingestion.Tests;

public sealed class RiotApiClientTests
{
    // Placeholder value only — never a real Riot key. Validation step 4 of Phase 4 greps stdout
    // to confirm this literal never appears in log output, proving the client doesn't log headers.
    private const string TestApiKey = "TEST-API-KEY-PLACEHOLDER-DO-NOT-LOG";

    private static string LoadFixture(string fileName)
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));

    private static RiotApiClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new FixtureHttpMessageHandler(responder);
        var httpClient = new HttpClient(handler);
        var factory = new SingleClientHttpClientFactory(httpClient);
        var options = Options.Create(new RiotApiOptions
        {
            ApiKey = TestApiKey,
            PlatformRegion = "euw1",
            ContinentalRegion = "europe",
        });
        return new RiotApiClient(factory, options);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json)
        => new(statusCode) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task GetAccountByRiotIdAsync_Success_DeserializesAndRoutesContinentally()
    {
        HttpRequestMessage? capturedRequest = null;
        var client = CreateClient(request =>
        {
            capturedRequest = request;
            return JsonResponse(HttpStatusCode.OK, LoadFixture("account_lookup.json"));
        });

        var result = await client.GetAccountByRiotIdAsync("Faded Sky", "NA1");

        var success = Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.AccountDto>.Success>(result);
        Assert.Equal("zX8dQeE4l3rK9wYtN2pV7sB1cF6hJ0mQ-uT5aG3iR8oL4nW9xC2vB7yD1kS6fH0e", success.Value.Puuid);
        Assert.Equal("Faded Sky", success.Value.GameName);
        Assert.Equal("NA1", success.Value.TagLine);

        Assert.NotNull(capturedRequest);
        Assert.Equal("europe.api.riotgames.com", capturedRequest!.RequestUri!.Host);
        Assert.Contains("/riot/account/v1/accounts/by-riot-id/Faded%20Sky/NA1", capturedRequest.RequestUri.PathAndQuery);
        Assert.Equal(TestApiKey, capturedRequest.Headers.GetValues("X-Riot-Token").Single());
    }

    [Fact]
    public async Task GetSummonerByPuuidAsync_RoutesToPlatformHost()
    {
        HttpRequestMessage? capturedRequest = null;
        var client = CreateClient(request =>
        {
            capturedRequest = request;
            return JsonResponse(HttpStatusCode.NotFound, LoadFixture("error_404.json"));
        });

        await client.GetSummonerByPuuidAsync("some-puuid");

        Assert.Equal("euw1.api.riotgames.com", capturedRequest!.RequestUri!.Host);
    }

    [Fact]
    public async Task GetSummonerByPuuidAsync_NotFound_ReturnsNotFoundResult()
    {
        var client = CreateClient(_ => JsonResponse(HttpStatusCode.NotFound, LoadFixture("error_404.json")));

        var result = await client.GetSummonerByPuuidAsync("missing-puuid");

        Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.SummonerDto>.NotFound>(result);
    }

    [Fact]
    public async Task GetSummonerByPuuidAsync_RateLimited_ReturnsRateLimitedResultWithRetryAfter()
    {
        var client = CreateClient(_ =>
        {
            var response = JsonResponse((HttpStatusCode)429, LoadFixture("error_429.json"));
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(2));
            return response;
        });

        var result = await client.GetSummonerByPuuidAsync("throttled-puuid");

        var rateLimited = Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.SummonerDto>.RateLimited>(result);
        Assert.Equal(TimeSpan.FromSeconds(2), rateLimited.RetryAfter);
    }

    [Fact]
    public async Task GetMatchByIdAsync_MalformedJson_ReturnsParseErrorWithoutThrowing()
    {
        var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, LoadFixture("match_malformed.json")));

        var result = await client.GetMatchByIdAsync("NA1_4901234567");

        Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.MatchDto>.ParseError>(result);
    }

    [Fact]
    public async Task GetMatchByIdAsync_Success_DeserializesFullMatchShape()
    {
        var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, LoadFixture("match_full.json")));

        var result = await client.GetMatchByIdAsync("NA1_4901234567");

        var success = Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.MatchDto>.Success>(result);
        var match = success.Value;

        Assert.Equal("NA1_4901234567", match.Metadata.MatchId);
        Assert.Equal(10, match.Metadata.Participants.Count);
        Assert.Equal(10, match.Info.Participants.Count);
        Assert.Equal(2, match.Info.Teams.Count);
        Assert.Equal(420, match.Info.QueueId);

        var zed = match.Info.Participants.Single(p => p.ParticipantId == 1);
        Assert.Equal("Zed", zed.ChampionName);
        Assert.Equal(9, zed.Kills);
        Assert.False(zed.Win);
        Assert.Equal(5.0, zed.Challenges.Kda);
        Assert.Equal(4, zed.Perks.StatPerks.Offense == 5008 ? zed.Perks.Styles.Count : zed.Perks.Styles.Count is var c ? c : c);

        var losingTeam = match.Info.Teams.Single(t => t.TeamId == 100);
        Assert.False(losingTeam.Win);
        Assert.Equal(2, losingTeam.Bans.Count);
        Assert.True(losingTeam.Objectives.Dragon.First);
        Assert.Equal(2, losingTeam.Objectives.Dragon.Kills);
        Assert.Equal(4, losingTeam.Objectives.Horde.Kills);

        var winningTeam = match.Info.Teams.Single(t => t.TeamId == 200);
        Assert.True(winningTeam.Win);
    }

    [Fact]
    public async Task GetMatchTimelineByIdAsync_Success_DeserializesEachKnownEventTypeAndFallsBackForUnknown()
    {
        var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, LoadFixture("timeline_full.json")));

        var result = await client.GetMatchTimelineByIdAsync("NA1_4901234567");

        var success = Assert.IsType<RiotApiResult<Clarity.Ingestion.RiotApi.Models.MatchTimelineDto>.Success>(result);
        var timeline = success.Value;

        Assert.Equal(2, timeline.Info.Frames.Count);

        var firstFrameEvents = timeline.Info.Frames[0].Events;
        Assert.Equal(8, firstFrameEvents.Count);

        var kill = Assert.Single(firstFrameEvents.OfType<ChampionKillEventDto>());
        Assert.Equal(1, kill.KillerId);
        Assert.Equal(2, kill.VictimId);
        Assert.Equal([3], kill.AssistingParticipantIds);

        var wardPlaced = Assert.Single(firstFrameEvents.OfType<WardPlacedEventDto>());
        Assert.Equal("YELLOW_TRINKET", wardPlaced.WardType);

        var wardKill = Assert.Single(firstFrameEvents.OfType<WardKillEventDto>());
        Assert.Equal("CONTROL_WARD", wardKill.WardType);

        var eliteMonster = Assert.Single(firstFrameEvents.OfType<EliteMonsterKillEventDto>());
        Assert.Equal("DRAGON", eliteMonster.MonsterType);
        Assert.Equal("FIRE_DRAGON", eliteMonster.MonsterSubType);

        var buildingKill = Assert.Single(firstFrameEvents.OfType<BuildingKillEventDto>());
        Assert.Equal("OUTER_TURRET", buildingKill.TowerType);

        var itemPurchased = Assert.Single(firstFrameEvents.OfType<ItemPurchasedEventDto>());
        Assert.Equal(3142, itemPurchased.ItemId);

        var skillLevelUp = Assert.Single(firstFrameEvents.OfType<SkillLevelUpEventDto>());
        Assert.Equal(2, skillLevelUp.SkillSlot);

        var levelUp = Assert.Single(firstFrameEvents.OfType<LevelUpEventDto>());
        Assert.Equal(6, levelUp.Level);

        var secondFrameEvents = timeline.Info.Frames[1].Events;
        var unknown = Assert.Single(secondFrameEvents.OfType<UnknownGameEventDto>());
        Assert.Equal("OBJECTIVE_BOUNTY_PRESTART", unknown.Type);
        Assert.True(unknown.RawProperties.ContainsKey("teamId"));

        var frame1Participant1 = timeline.Info.Frames[0].ParticipantFrames["1"];
        Assert.Equal(6, frame1Participant1.Level);
        Assert.Equal(5230, frame1Participant1.Position.X);
    }
}
```

**Note on Step 1 above:** the `Assert.Equal(4, zed.Perks.StatPerks.Offense == 5008 ? ... : ...)` line is a placeholder-shaped expression that must NOT ship — fix it before running tests. Replace it with a direct, real assertion:

```csharp
Assert.Equal(2, zed.Perks.Styles.Count);
Assert.Equal(5008, zed.Perks.StatPerks.Offense);
```

- [ ] **Step 2: Run the tests**

Run: `dotnet test tests/Clarity.Ingestion.Tests/Clarity.Ingestion.Tests.csproj`
Expected: all tests pass. If any DTO field name mismatches a fixture key (case-insensitive camelCase matching should absorb most naming differences), fix the DTO or fixture — do not loosen an assertion to dodge a real mismatch.

- [ ] **Step 3: Commit**

```bash
git add tests/Clarity.Ingestion.Tests/RiotApiClientTests.cs
git commit -m "test(ingestion): cover Riot API client success/429/404/parse-error contract"
```

---

## Task 8: Full-solution validation

**Files:** none (verification only).

- [ ] **Step 1: Full solution build**

Run: `dotnet build Clarity.sln`
Expected: 0 errors, 0 warnings (root `Directory.Build.props` has `TreatWarningsAsErrors=true` for `src/`).

- [ ] **Step 2: Full solution test**

Run: `dotnet test Clarity.sln 2>&1 | tee /tmp/phase4-test-output.txt`
Expected: `Clarity.Ingestion.Tests` — all tests pass. `Clarity.Api.IntegrationTests` requires a running Docker daemon (pre-existing, unrelated to this phase — CI's `ubuntu-latest` runner has Docker; if running locally without Docker Desktop running, those specific tests fail with `DockerUnavailableException`, not from anything in this change set). Note that pre-existing condition explicitly in the completion summary rather than silently treating it as a Phase 4 regression.

- [ ] **Step 3: Grep for the placeholder API key**

Run: `grep -c "TEST-API-KEY-PLACEHOLDER-DO-NOT-LOG" /tmp/phase4-test-output.txt`
Expected: `0` — the literal must never appear in test/log output, confirming `RiotApiClient` never logs the `X-Riot-Token` header value. (It legitimately appears once in the test source file itself — that's fine and expected; this check is about runtime output, not source.)

- [ ] **Step 4: Format check**

Run: `dotnet format --verify-no-changes`
Expected: exits 0. If it reports diffs, run `dotnet format` once, review the diff for anything unexpected, then re-run `--verify-no-changes`.

- [ ] **Step 5: Final commit (only if Step 4 produced formatting changes)**

```bash
git add -A
git commit -m "chore(ingestion): apply dotnet format"
```

---

## Self-Review Notes (already folded into the tasks above)

- **Spec coverage:** all 5 §8.1 FEASIBLE endpoints (Task 5), continental vs. platform routing both configurable (Task 1 `RiotApiOptions`, Task 5 `BuildContinentalUri`/`BuildPlatformUri`), 4 result outcomes without throwing for expected ones (Task 1 `RiotApiResult<T>`, Task 5 `GetAsync<T>`), 8 required derived event types + `UnknownGameEventDto` fallback (Task 4), new test project + `.sln` registration called out explicitly (Task 1 Steps 1–2), fixtures for all 5 required scenarios + malformed JSON (Task 6), fake-handler-based tests with no real network calls (Task 6–7), all 4 validation commands (Task 8).
- **Type consistency check performed:** `HttpClientName` used identically in `RiotApiClient.cs` and `ServiceCollectionExtensions.cs`; `RiotApiJsonOptions.Default` used identically in `RiotApiClient.GetAsync<T>` and available to tests if needed; every DTO property name referenced in `RiotApiClientTests.cs` (Task 7) matches the exact PascalCase property declared in Tasks 2–4 and the exact camelCase JSON key written in Task 6's fixtures.
