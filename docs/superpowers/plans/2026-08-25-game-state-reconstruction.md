# Game State Reconstruction (Phase 7) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Turn raw, already-persisted Match/Timeline JSON (Phase 6) into a chronological, strongly-typed, queryable `ReconstructedTimeline` — pure, in-process, with zero dependency on `Clarity.Ingestion` — and persist it as a new JSONB artifact table via a Worker-side orchestrator.

**Architecture:** `Clarity.Analysis/GameState/` owns its own private "raw" parsing DTOs (mirroring Riot's JSON shape, independently defined — never referencing `Clarity.Ingestion.RiotApi.Models`) and a public `Models/` output shape (`ParticipantFrame`, `ParticipantFrameSeries`, 8 concrete `NormalizedGameEvent` types + `UnknownGameEvent`, `ReconstructedTimeline`). `GameStateReconstructor.Reconstruct(rawTimelineJson, rawMatchJson)` is a pure, synchronous function — deserialize, flatten per-minute frames into per-participant series, flatten+sort all events chronologically, enrich each series with champion/team identity pulled from the match JSON. `Clarity.Worker`'s new `AnalysisPipelineOrchestrator` reads the two raw JSON columns via `ClarityDbContext` (a direct EF shadow-property projection — `IMatchRepository` exposes no getter for them, and extending it is out of this phase's scope), calls the reconstructor, and upserts the result through a new `IReconstructedTimelineRepository` into `analysis.reconstructed_timelines`.

**Tech Stack:** `System.Text.Json` only (no new packages), EF Core 9 (existing), xUnit (existing).

## Global Constraints

- Touch only `src/Clarity.Analysis/GameState/`, `src/Clarity.Persistence` (the new `ReconstructedTimeline` entity/config/repository/DbSet/migration — nothing else in Persistence), `src/Clarity.Worker` (the new `AnalysisPipelineOrchestrator` + its DI registration in `Program.cs`), and the FixtureTests project. `tests/Clarity.Analysis.Tests` is also touched for the plain unit tests the Testing section explicitly asks for (the condensed Constraints bullet list doesn't name it, but the Testing section does — same kind of minor, necessary gap seen in every prior phase's file-scope note).
- `Clarity.Analysis.csproj` gains **zero** new `ProjectReference`s — it already references only `Clarity.Domain`, and this phase doesn't need to add or remove that. The architecture test (`DependencyRulesTests`) must keep passing unchanged.
- No new NuGet packages. No position interpolation — expose only the raw per-minute snapshots Riot actually sent; do not add a method that would compute an in-between position, even as a convenience.
- `ReconstructedTimeline` (the Persistence entity) is defined directly in `Clarity.Persistence` rather than `Clarity.Domain` — `Clarity.Domain` isn't in this phase's touch list, and this is a derived/computed artifact (JSONB blob storage), not a core business entity, matching how Phase 6 kept `raw_match_json`/`raw_timeline_json` off the `Match` domain entity too.
- Do not implement the Player Knowledge Engine, Decision Engine, or any later analysis logic. Do not wire `AnalysisPipelineOrchestrator` into `RecurringIngestionScheduler` (Phase 6) — that chaining is a later integration concern, not asked for here; build the capability as a standalone, callable component only.

## File Structure

```
src/Clarity.Analysis/GameState/
  Models/
    Position.cs
    ParticipantFrame.cs
    ParticipantFrameSeries.cs
    ReconstructedTimeline.cs
    Events/
      NormalizedGameEvent.cs
      ChampionKillEvent.cs
      WardPlacedEvent.cs
      WardKilledEvent.cs
      BuildingDestroyedEvent.cs
      MonsterKilledEvent.cs
      ItemPurchasedEvent.cs
      SkillLevelUpEvent.cs
      LevelUpEvent.cs
      UnknownGameEvent.cs
  Raw/
    RawTimelineDto.cs        (RawTimelineDto + RawTimelineMetadataDto + RawTimelineInfoDto + RawTimelineParticipantDto)
    RawFrameDto.cs            (RawFrameDto + RawParticipantFrameDto + RawPositionDto)
    RawMatchDto.cs             (RawMatchDto + RawMatchInfoDto + RawMatchParticipantDto)
  Json/
    NormalizedGameEventJsonConverter.cs
    GameStateJsonOptions.cs
  GameStateReconstructionException.cs
  IGameStateReconstructor.cs
  GameStateReconstructor.cs
  (Class1.cs deleted — scaffold placeholder)

src/Clarity.Persistence/
  Entities/ReconstructedTimeline.cs
  Configurations/ReconstructedTimelineConfiguration.cs
  Repositories/ReconstructedTimelineRepository.cs
  ClarityDbContext.cs (modify — add DbSet)
  Migrations/{ts}_AddReconstructedTimelines.cs (generated)

src/Clarity.Worker/
  Analysis/AnalysisPipelineOrchestrator.cs
  Program.cs (modify — DI wiring)

tests/Clarity.Analysis.Tests/GameState/
  Fixtures/{match.json,timeline.json,remade_match.json,remade_timeline.json}
  GameStateReconstructorTests.cs

tests/Clarity.Analysis.FixtureTests/GameState/
  Fixtures/{match.json,timeline.json}
  Golden/reconstructed-timeline.golden.json
  GameStateReconstructorGoldenTests.cs
  README.md
  (Class1.cs — FixtureTests csproj has none currently; project reference to Clarity.Analysis + xUnit already present)
```

---

## Task 1: Analysis-internal model types

**Files:** all of `src/Clarity.Analysis/GameState/Models/**`.

- [ ] **Step 1: `Position.cs`**

```csharp
namespace Clarity.Analysis.GameState.Models;

public sealed record Position(int X, int Y);
```

- [ ] **Step 2: `ParticipantFrame.cs`**

```csharp
namespace Clarity.Analysis.GameState.Models;

/// <summary>
/// One participant's snapshot at one Timeline-V5 frame boundary (~1/minute — Spec §8.2: this is
/// the actual granularity Riot provides; nothing between frames is fabricated or interpolated).
/// </summary>
public sealed record ParticipantFrame
{
    public required long Timestamp { get; init; }
    public Position? Position { get; init; }
    public required int CurrentGold { get; init; }
    public required int TotalGold { get; init; }
    public required int Level { get; init; }
    public required int Xp { get; init; }
    public required int MinionsKilled { get; init; }
    public required int JungleMinionsKilled { get; init; }
}
```

- [ ] **Step 3: `ParticipantFrameSeries.cs`**

```csharp
namespace Clarity.Analysis.GameState.Models;

/// <summary>One participant's full chronological frame history for a match, enriched with identity pulled from the match JSON (champion/team) so later engines never need to re-touch raw JSON.</summary>
public sealed record ParticipantFrameSeries
{
    public required int ParticipantId { get; init; }
    public required string Puuid { get; init; }
    public required int ChampionId { get; init; }
    public required string ChampionName { get; init; }
    public required int TeamId { get; init; }
    public required IReadOnlyList<ParticipantFrame> Frames { get; init; }
}
```

- [ ] **Step 4: `Events/NormalizedGameEvent.cs`**

```csharp
namespace Clarity.Analysis.GameState.Models.Events;

/// <summary>
/// Base type for one Timeline-V5 event, normalized into Clarity.Analysis's own strongly-typed
/// shape. Deserialization is handled by NormalizedGameEventJsonConverter, which switches on the
/// "type" discriminator and falls back to UnknownGameEvent for anything not modeled below — an
/// unrecognized event must never throw or be silently dropped.
/// </summary>
public abstract record NormalizedGameEvent
{
    public required long Timestamp { get; init; }
    public required string Type { get; init; }
}
```

- [ ] **Step 5: the 8 derived events + UnknownGameEvent**

`ChampionKillEvent.cs`:
```csharp
namespace Clarity.Analysis.GameState.Models.Events;

public sealed record ChampionKillEvent : NormalizedGameEvent
{
    public required int KillerId { get; init; }
    public required int VictimId { get; init; }
    public required IReadOnlyList<int> AssistingParticipantIds { get; init; }
    public required Position Position { get; init; }
    public required int Bounty { get; init; }
    public required int KillStreakLength { get; init; }
}
```

`WardPlacedEvent.cs`:
```csharp
namespace Clarity.Analysis.GameState.Models.Events;

public sealed record WardPlacedEvent : NormalizedGameEvent
{
    public required string WardType { get; init; }
    public required int CreatorId { get; init; }
}
```

`WardKilledEvent.cs`:
```csharp
namespace Clarity.Analysis.GameState.Models.Events;

public sealed record WardKilledEvent : NormalizedGameEvent
{
    public required string WardType { get; init; }
    public required int KillerId { get; init; }
}
```

`BuildingDestroyedEvent.cs`:
```csharp
namespace Clarity.Analysis.GameState.Models.Events;

public sealed record BuildingDestroyedEvent : NormalizedGameEvent
{
    public required int TeamId { get; init; }
    public required string BuildingType { get; init; }
    public required string LaneType { get; init; }
    public string? TowerType { get; init; }
    public required int KillerId { get; init; }
    public required IReadOnlyList<int> AssistingParticipantIds { get; init; }
    public required Position Position { get; init; }
}
```

`MonsterKilledEvent.cs`:
```csharp
namespace Clarity.Analysis.GameState.Models.Events;

public sealed record MonsterKilledEvent : NormalizedGameEvent
{
    public required int KillerId { get; init; }
    public required int KillerTeamId { get; init; }
    public required string MonsterType { get; init; }
    public string? MonsterSubType { get; init; }
    public required Position Position { get; init; }
}
```

`ItemPurchasedEvent.cs`:
```csharp
namespace Clarity.Analysis.GameState.Models.Events;

public sealed record ItemPurchasedEvent : NormalizedGameEvent
{
    public required int ParticipantId { get; init; }
    public required int ItemId { get; init; }
}
```

`SkillLevelUpEvent.cs`:
```csharp
namespace Clarity.Analysis.GameState.Models.Events;

public sealed record SkillLevelUpEvent : NormalizedGameEvent
{
    public required int ParticipantId { get; init; }
    public required int SkillSlot { get; init; }
    public required string LevelUpType { get; init; }
}
```

`LevelUpEvent.cs`:
```csharp
namespace Clarity.Analysis.GameState.Models.Events;

public sealed record LevelUpEvent : NormalizedGameEvent
{
    public required int ParticipantId { get; init; }
    public required int Level { get; init; }
}
```

`UnknownGameEvent.cs`:
```csharp
using System.Text.Json;

namespace Clarity.Analysis.GameState.Models.Events;

/// <summary>Fallback for any Timeline-V5 event type not in the 8 modeled types — e.g. OBJECTIVE_BOUNTY_PRESTART, seen in the Phase 4 fixture. Never guessed into a wrong bucket.</summary>
public sealed record UnknownGameEvent : NormalizedGameEvent
{
    public required IReadOnlyDictionary<string, JsonElement> RawProperties { get; init; }
}
```

- [ ] **Step 6: `ReconstructedTimeline.cs`**

```csharp
using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.GameState.Models;

/// <summary>The output of GameStateReconstructor.Reconstruct — chronological, typed, queryable. Every later analysis engine (Phase 8+) consumes this, never raw JSON.</summary>
public sealed record ReconstructedTimeline
{
    public required string RiotMatchId { get; init; }
    public required string GameVersion { get; init; }
    public required int QueueId { get; init; }
    public required long FrameIntervalMs { get; init; }
    public required IReadOnlyList<ParticipantFrameSeries> ParticipantFrameSeries { get; init; }
    public required IReadOnlyList<NormalizedGameEvent> Events { get; init; }
}
```

- [ ] **Step 7: Build**

Run: `dotnet build src/Clarity.Analysis/Clarity.Analysis.csproj`
Expected: succeeds (pure data types, no logic yet).

- [ ] **Step 8: Commit**

```bash
git add src/Clarity.Analysis/GameState/Models/
git commit -m "feat(analysis): add Game State Reconstruction model types"
```

---

## Task 2: Raw parsing DTOs + polymorphic converter

**Files:** `src/Clarity.Analysis/GameState/Raw/*.cs`, `src/Clarity.Analysis/GameState/Json/*.cs`.

- [ ] **Step 1: `Raw/RawMatchDto.cs`**

```csharp
namespace Clarity.Analysis.GameState.Raw;

/// <summary>
/// Minimal, Clarity.Analysis-private mirror of the match JSON fields the reconstructor actually
/// needs (champion/team identity per participant + a few match-level facts) — deliberately not
/// the Ingestion project's MatchDto (architectural isolation: Clarity.Analysis must never
/// reference Clarity.Ingestion).
/// </summary>
internal sealed class RawMatchDto
{
    public required RawMatchInfoDto Info { get; init; }
}

internal sealed class RawMatchInfoDto
{
    public required string GameVersion { get; init; }
    public required int QueueId { get; init; }
    public required IReadOnlyList<RawMatchParticipantDto> Participants { get; init; }
}

internal sealed class RawMatchParticipantDto
{
    public required int ParticipantId { get; init; }
    public required string Puuid { get; init; }
    public required int ChampionId { get; init; }
    public required string ChampionName { get; init; }
    public required int TeamId { get; init; }
}
```

- [ ] **Step 2: `Raw/RawFrameDto.cs`**

```csharp
using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.GameState.Raw;

internal sealed class RawFrameDto
{
    public required long Timestamp { get; init; }
    public required IReadOnlyDictionary<string, RawParticipantFrameDto> ParticipantFrames { get; init; }
    public required IReadOnlyList<NormalizedGameEvent> Events { get; init; }
}

internal sealed class RawParticipantFrameDto
{
    public required int ParticipantId { get; init; }
    public RawPositionDto? Position { get; init; }
    public required int CurrentGold { get; init; }
    public required int TotalGold { get; init; }
    public required int Level { get; init; }
    public required int Xp { get; init; }
    public required int MinionsKilled { get; init; }
    public required int JungleMinionsKilled { get; init; }
}

internal sealed class RawPositionDto
{
    public required int X { get; init; }
    public required int Y { get; init; }
}
```

Note: `RawFrameDto.Events` deserializes straight into `IReadOnlyList<NormalizedGameEvent>` — the polymorphic converter (Step 4 below) does the type-discrimination inline, no separate raw-event DTO needed.

- [ ] **Step 3: `Raw/RawTimelineDto.cs`**

```csharp
namespace Clarity.Analysis.GameState.Raw;

internal sealed class RawTimelineDto
{
    public required RawTimelineMetadataDto Metadata { get; init; }
    public required RawTimelineInfoDto Info { get; init; }
}

internal sealed class RawTimelineMetadataDto
{
    public required string MatchId { get; init; }
}

internal sealed class RawTimelineInfoDto
{
    public required long FrameInterval { get; init; }
    public required IReadOnlyList<RawFrameDto> Frames { get; init; }
}
```

(No `Participants` list needed here — `RawMatchParticipantDto` already carries `Puuid` per `ParticipantId`, so the match JSON alone supplies the identity mapping; the timeline JSON's own `info.participants` would be redundant for this purpose.)

- [ ] **Step 4: `Json/NormalizedGameEventJsonConverter.cs`**

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.GameState.Json;

/// <summary>
/// Reads the "type" discriminator on a Timeline-V5 event and deserializes into the matching
/// NormalizedGameEvent derived type, or UnknownGameEvent if unrecognized. Symmetric: also used
/// to write events (serializing by runtime type), so this same converter round-trips both raw
/// Riot timeline JSON (Reconstruct's input) and Clarity's own persisted normalized_events_json
/// (Reconstruct's output, stored by AnalysisPipelineOrchestrator) — the normalized shape mirrors
/// Riot's real field names directly, so no separate storage format is needed.
/// </summary>
public sealed class NormalizedGameEventJsonConverter : JsonConverter<NormalizedGameEvent>
{
    public override NormalizedGameEvent Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        var type = root.TryGetProperty("type", out var typeProperty) ? typeProperty.GetString() : null;
        var rawJson = root.GetRawText();

        return type switch
        {
            "CHAMPION_KILL" => Deserialize<ChampionKillEvent>(rawJson, options),
            "WARD_PLACED" => Deserialize<WardPlacedEvent>(rawJson, options),
            "WARD_KILL" => Deserialize<WardKilledEvent>(rawJson, options),
            "BUILDING_KILL" => Deserialize<BuildingDestroyedEvent>(rawJson, options),
            "ELITE_MONSTER_KILL" => Deserialize<MonsterKilledEvent>(rawJson, options),
            "ITEM_PURCHASED" => Deserialize<ItemPurchasedEvent>(rawJson, options),
            "SKILL_LEVEL_UP" => Deserialize<SkillLevelUpEvent>(rawJson, options),
            "LEVEL_UP" => Deserialize<LevelUpEvent>(rawJson, options),
            _ => ReadUnknown(root, type),
        };
    }

    public override void Write(Utf8JsonWriter writer, NormalizedGameEvent value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value, value.GetType(), options);

    private static T Deserialize<T>(string rawJson, JsonSerializerOptions options)
        where T : NormalizedGameEvent
        => JsonSerializer.Deserialize<T>(rawJson, options)
           ?? throw new GameStateReconstructionException($"Timeline event of type {typeof(T).Name} deserialized to null.");

    private static UnknownGameEvent ReadUnknown(JsonElement root, string? type)
    {
        var rawProperties = new Dictionary<string, JsonElement>();
        foreach (var property in root.EnumerateObject())
        {
            rawProperties[property.Name] = property.Value.Clone();
        }

        return new UnknownGameEvent
        {
            Timestamp = root.TryGetProperty("timestamp", out var timestampProperty) ? timestampProperty.GetInt64() : 0,
            Type = type ?? "UNKNOWN",
            RawProperties = rawProperties,
        };
    }
}
```

- [ ] **Step 5: `Json/GameStateJsonOptions.cs`**

```csharp
using System.Text.Json;
using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.GameState.Json;

public static class GameStateJsonOptions
{
    public static readonly JsonSerializerOptions Default = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };
        options.Converters.Add(new NormalizedGameEventJsonConverter());
        return options;
    }
}
```

- [ ] **Step 6: `GameStateReconstructionException.cs`**

```csharp
namespace Clarity.Analysis.GameState;

public sealed class GameStateReconstructionException(string message) : Exception(message);
```

- [ ] **Step 7: Build**

Run: `dotnet build src/Clarity.Analysis/Clarity.Analysis.csproj`
Expected: succeeds.

- [ ] **Step 8: Commit**

```bash
git add src/Clarity.Analysis/GameState/Raw/ src/Clarity.Analysis/GameState/Json/ src/Clarity.Analysis/GameState/GameStateReconstructionException.cs
git commit -m "feat(analysis): add raw parsing DTOs and polymorphic event converter"
```

---

## Task 3: GameStateReconstructor

**Files:** `src/Clarity.Analysis/GameState/{IGameStateReconstructor,GameStateReconstructor}.cs`; delete `src/Clarity.Analysis/Class1.cs`.

- [ ] **Step 1: `IGameStateReconstructor.cs`**

```csharp
using Clarity.Analysis.GameState.Models;

namespace Clarity.Analysis.GameState;

public interface IGameStateReconstructor
{
    /// <summary>
    /// Pure — no I/O, no database access, no network calls. Same input always produces the same
    /// output. Throws GameStateReconstructionException only for genuinely malformed JSON (the
    /// raw payloads were already successfully parsed once by Phase 4's RiotApiClient before
    /// storage, so a failure here signals real data corruption, not an expected outcome).
    /// </summary>
    ReconstructedTimeline Reconstruct(string rawTimelineJson, string rawMatchJson);
}
```

- [ ] **Step 2: `GameStateReconstructor.cs`**

```csharp
using System.Text.Json;
using Clarity.Analysis.GameState.Json;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Raw;

namespace Clarity.Analysis.GameState;

public sealed class GameStateReconstructor : IGameStateReconstructor
{
    public const string CurrentEngineVersion = "1.0.0";

    public ReconstructedTimeline Reconstruct(string rawTimelineJson, string rawMatchJson)
    {
        var timeline = JsonSerializer.Deserialize<RawTimelineDto>(rawTimelineJson, GameStateJsonOptions.Default)
            ?? throw new GameStateReconstructionException("Timeline JSON deserialized to null.");
        var match = JsonSerializer.Deserialize<RawMatchDto>(rawMatchJson, GameStateJsonOptions.Default)
            ?? throw new GameStateReconstructionException("Match JSON deserialized to null.");

        var participantMeta = match.Info.Participants.ToDictionary(p => p.ParticipantId);

        var framesByParticipant = new Dictionary<int, List<ParticipantFrame>>();
        var events = new List<Models.Events.NormalizedGameEvent>();

        foreach (var frame in timeline.Info.Frames)
        {
            foreach (var (participantIdKey, rawFrame) in frame.ParticipantFrames)
            {
                var participantId = int.Parse(participantIdKey);
                var participantFrame = new ParticipantFrame
                {
                    Timestamp = frame.Timestamp,
                    Position = rawFrame.Position is null ? null : new Position(rawFrame.Position.X, rawFrame.Position.Y),
                    CurrentGold = rawFrame.CurrentGold,
                    TotalGold = rawFrame.TotalGold,
                    Level = rawFrame.Level,
                    Xp = rawFrame.Xp,
                    MinionsKilled = rawFrame.MinionsKilled,
                    JungleMinionsKilled = rawFrame.JungleMinionsKilled,
                };

                if (!framesByParticipant.TryGetValue(participantId, out var list))
                {
                    list = [];
                    framesByParticipant[participantId] = list;
                }

                list.Add(participantFrame);
            }

            events.AddRange(frame.Events);
        }

        var series = framesByParticipant
            .OrderBy(kv => kv.Key)
            .Select(kv =>
            {
                participantMeta.TryGetValue(kv.Key, out var meta);
                return new ParticipantFrameSeries
                {
                    ParticipantId = kv.Key,
                    Puuid = meta?.Puuid ?? string.Empty,
                    ChampionId = meta?.ChampionId ?? 0,
                    ChampionName = meta?.ChampionName ?? string.Empty,
                    TeamId = meta?.TeamId ?? 0,
                    Frames = [.. kv.Value.OrderBy(f => f.Timestamp)],
                };
            })
            .ToList();

        return new ReconstructedTimeline
        {
            RiotMatchId = timeline.Metadata.MatchId,
            GameVersion = match.Info.GameVersion,
            QueueId = match.Info.QueueId,
            FrameIntervalMs = timeline.Info.FrameInterval,
            ParticipantFrameSeries = series,
            Events = [.. events.OrderBy(e => e.Timestamp)],
        };
    }
}
```

- [ ] **Step 3: Delete the scaffold placeholder**

Run: `git rm src/Clarity.Analysis/Class1.cs`

`DependencyRulesTests.cs` anchors `Assembly` resolution via `typeof(Class1).Assembly` — check whether it still compiles after deletion; if it breaks, that test file needs a different anchor type (e.g. `typeof(GameStateReconstructor).Assembly`). Since that test file isn't in this phase's touch list, prefer NOT deleting `Class1.cs` if it turns out to be load-bearing — verify with a build first before deciding.

- [ ] **Step 4: Build**

Run: `dotnet build Clarity.sln`
Expected: succeeds; specifically check whether `Clarity.Analysis.Tests` still compiles (the `Class1` anchor question from Step 3).

- [ ] **Step 5: Commit**

```bash
git add src/Clarity.Analysis/GameState/IGameStateReconstructor.cs src/Clarity.Analysis/GameState/GameStateReconstructor.cs
git commit -m "feat(analysis): implement GameStateReconstructor"
```

---

## Task 4: Unit tests (Clarity.Analysis.Tests) + edge-case fixture

**Files:** `tests/Clarity.Analysis.Tests/GameState/Fixtures/{match.json,timeline.json,remade_match.json,remade_timeline.json}`, `tests/Clarity.Analysis.Tests/GameState/GameStateReconstructorTests.cs`, `tests/Clarity.Analysis.Tests/Clarity.Analysis.Tests.csproj` (add fixture copy-to-output).

- [ ] **Step 1: Copy the Phase 4 fixture content**

`Fixtures/match.json` and `Fixtures/timeline.json` = exact copies of `tests/Clarity.Ingestion.Tests/Fixtures/match_full.json` and `timeline_full.json` (already read in full above — reuse verbatim).

- [ ] **Step 2: Write the remade/very-short-game edge-case fixtures**

`Fixtures/remade_match.json`:
```json
{
  "metadata": { "dataVersion": "2", "matchId": "NA1_5500000001", "participants": ["puuid-r1", "puuid-r2"] },
  "info": {
    "endOfGameResult": "GameComplete",
    "gameCreation": 1732300800000,
    "gameDuration": 68,
    "gameEndTimestamp": 1732300868000,
    "gameId": 5500000001,
    "gameMode": "CLASSIC",
    "gameName": "teambuilder-match-5500000001",
    "gameStartTimestamp": 1732300800000,
    "gameType": "MATCHED_GAME",
    "gameVersion": "14.23.601.1234",
    "mapId": 11,
    "platformId": "NA1",
    "queueId": 420,
    "tournamentCode": "",
    "participants": [
      { "puuid": "puuid-r1", "participantId": 1, "summonerId": "s1", "summonerName": "", "riotIdGameName": "Remade One", "riotIdTagline": "NA1", "championId": 1, "championName": "Annie", "champLevel": 1, "teamId": 100, "teamPosition": "", "lane": "NONE", "role": "NONE", "kills": 0, "deaths": 0, "assists": 0, "win": false, "goldEarned": 500, "goldSpent": 0, "totalMinionsKilled": 0, "neutralMinionsKilled": 0, "visionScore": 0, "totalDamageDealtToChampions": 0, "damageDealtToObjectives": 0, "totalDamageTaken": 0, "item0": 0, "item1": 0, "item2": 0, "item3": 0, "item4": 0, "item5": 0, "item6": 0, "summoner1Id": 4, "summoner2Id": 12, "perks": { "statPerks": { "offense": 5008, "flex": 5008, "defense": 5001 }, "styles": [] } },
      { "puuid": "puuid-r2", "participantId": 2, "summonerId": "s2", "summonerName": "", "riotIdGameName": "Remade Two", "riotIdTagline": "NA1", "championId": 2, "championName": "Olaf", "champLevel": 1, "teamId": 200, "teamPosition": "", "lane": "NONE", "role": "NONE", "kills": 0, "deaths": 0, "assists": 0, "win": true, "goldEarned": 500, "goldSpent": 0, "totalMinionsKilled": 0, "neutralMinionsKilled": 0, "visionScore": 0, "totalDamageDealtToChampions": 0, "damageDealtToObjectives": 0, "totalDamageTaken": 0, "item0": 0, "item1": 0, "item2": 0, "item3": 0, "item4": 0, "item5": 0, "item6": 0, "summoner1Id": 4, "summoner2Id": 12, "perks": { "statPerks": { "offense": 5008, "flex": 5008, "defense": 5001 }, "styles": [] } }
    ],
    "teams": [
      { "teamId": 100, "win": false, "bans": [], "objectives": { "baron": {"first":false,"kills":0}, "champion": {"first":false,"kills":0}, "dragon": {"first":false,"kills":0}, "horde": {"first":false,"kills":0}, "inhibitor": {"first":false,"kills":0}, "riftHerald": {"first":false,"kills":0}, "tower": {"first":false,"kills":0} } },
      { "teamId": 200, "win": true, "bans": [], "objectives": { "baron": {"first":false,"kills":0}, "champion": {"first":false,"kills":0}, "dragon": {"first":false,"kills":0}, "horde": {"first":false,"kills":0}, "inhibitor": {"first":false,"kills":0}, "riftHerald": {"first":false,"kills":0}, "tower": {"first":false,"kills":0} } }
    ]
  }
}
```

`Fixtures/remade_timeline.json` (a single frame at t=0, no events — the remake happens before the first per-minute frame would even fire):
```json
{
  "metadata": { "dataVersion": "2", "matchId": "NA1_5500000001", "participants": ["puuid-r1", "puuid-r2"] },
  "info": {
    "frameInterval": 60000,
    "gameId": 5500000001,
    "frames": [
      {
        "timestamp": 0,
        "participantFrames": {
          "1": { "participantId": 1, "position": { "x": 100, "y": 100 }, "currentGold": 500, "goldPerSecond": 0, "totalGold": 500, "level": 1, "xp": 0, "minionsKilled": 0, "jungleMinionsKilled": 0, "timeEnemySpentControlled": 0, "damageStats": { "totalDamageDone": 0, "totalDamageDoneToChampions": 0, "totalDamageTaken": 0 }, "championStats": { "health": 500, "healthMax": 500, "armor": 30, "magicResist": 30, "attackDamage": 50, "abilityPower": 0, "movementSpeed": 340 } },
          "2": { "participantId": 2, "position": { "x": 14000, "y": 14000 }, "currentGold": 500, "goldPerSecond": 0, "totalGold": 500, "level": 1, "xp": 0, "minionsKilled": 0, "jungleMinionsKilled": 0, "timeEnemySpentControlled": 0, "damageStats": { "totalDamageDone": 0, "totalDamageDoneToChampions": 0, "totalDamageTaken": 0 }, "championStats": { "health": 500, "healthMax": 500, "armor": 30, "magicResist": 30, "attackDamage": 50, "abilityPower": 0, "movementSpeed": 340 } }
        },
        "events": []
      }
    ]
  }
}
```

- [ ] **Step 3: Add fixture copy-to-output in the csproj**

```xml
  <ItemGroup>
    <Content Include="GameState\Fixtures\**\*.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </Content>
  </ItemGroup>
```

- [ ] **Step 4: Write `GameStateReconstructorTests.cs`**

```csharp
using Clarity.Analysis.GameState;
using Clarity.Analysis.GameState.Models.Events;

namespace Clarity.Analysis.Tests.GameState;

public sealed class GameStateReconstructorTests
{
    private static string LoadFixture(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GameState", "Fixtures", fileName));

    private static readonly GameStateReconstructor Reconstructor = new();

    [Fact]
    public void Reconstruct_FullFixture_ProducesTwoSortedParticipantFrameSeries()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("timeline.json"), LoadFixture("match.json"));

        Assert.Equal(2, result.ParticipantFrameSeries.Count);
        Assert.Equal(1, result.ParticipantFrameSeries[0].ParticipantId);
        Assert.Equal(2, result.ParticipantFrameSeries[1].ParticipantId);
        Assert.Equal("Zed", result.ParticipantFrameSeries[0].ChampionName);
        Assert.Equal("puuid-p1", result.ParticipantFrameSeries[0].Puuid);
        Assert.Equal(100, result.ParticipantFrameSeries[0].TeamId);
    }

    [Fact]
    public void Reconstruct_FullFixture_FramesWithinASeriesAreChronologicallySortedWithRealPositions()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("timeline.json"), LoadFixture("match.json"));

        var participant1Frames = result.ParticipantFrameSeries.Single(s => s.ParticipantId == 1).Frames;
        Assert.Equal(2, participant1Frames.Count);
        Assert.Equal(600000, participant1Frames[0].Timestamp);
        Assert.Equal(660000, participant1Frames[1].Timestamp);
        Assert.Equal(5230, participant1Frames[0].Position!.X);
        Assert.Equal(8760, participant1Frames[0].Position!.Y);
        Assert.Equal(6, participant1Frames[0].Level);
    }

    [Fact]
    public void Reconstruct_FullFixture_EventsAreChronologicallySortedAcrossFrames()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("timeline.json"), LoadFixture("match.json"));

        Assert.Equal(9, result.Events.Count); // 8 known-type events in frame 1 + 1 unknown in frame 2
        Assert.True(result.Events.Zip(result.Events.Skip(1), (a, b) => a.Timestamp <= b.Timestamp).All(x => x));
    }

    [Fact]
    public void Reconstruct_FullFixture_ClassifiesEachKnownEventTypeCorrectly()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("timeline.json"), LoadFixture("match.json"));

        var kill = Assert.Single(result.Events.OfType<ChampionKillEvent>());
        Assert.Equal(1, kill.KillerId);
        Assert.Equal(2, kill.VictimId);
        Assert.Equal([3], kill.AssistingParticipantIds);

        var wardPlaced = Assert.Single(result.Events.OfType<WardPlacedEvent>());
        Assert.Equal("YELLOW_TRINKET", wardPlaced.WardType);

        var wardKilled = Assert.Single(result.Events.OfType<WardKilledEvent>());
        Assert.Equal("CONTROL_WARD", wardKilled.WardType);

        var monsterKilled = Assert.Single(result.Events.OfType<MonsterKilledEvent>());
        Assert.Equal("DRAGON", monsterKilled.MonsterType);
        Assert.Equal("FIRE_DRAGON", monsterKilled.MonsterSubType);

        var buildingDestroyed = Assert.Single(result.Events.OfType<BuildingDestroyedEvent>());
        Assert.Equal("OUTER_TURRET", buildingDestroyed.TowerType);

        var itemPurchased = Assert.Single(result.Events.OfType<ItemPurchasedEvent>());
        Assert.Equal(3142, itemPurchased.ItemId);

        var skillLevelUp = Assert.Single(result.Events.OfType<SkillLevelUpEvent>());
        Assert.Equal(2, skillLevelUp.SkillSlot);

        var levelUp = Assert.Single(result.Events.OfType<LevelUpEvent>());
        Assert.Equal(6, levelUp.Level);

        var unknown = Assert.Single(result.Events.OfType<UnknownGameEvent>());
        Assert.Equal("OBJECTIVE_BOUNTY_PRESTART", unknown.Type);
    }

    [Fact]
    public void Reconstruct_RemadeGameFixture_DoesNotThrowAndProducesMinimalOutput()
    {
        var result = Reconstructor.Reconstruct(LoadFixture("remade_timeline.json"), LoadFixture("remade_match.json"));

        Assert.Equal(2, result.ParticipantFrameSeries.Count);
        Assert.All(result.ParticipantFrameSeries, s => Assert.Single(s.Frames));
        Assert.Empty(result.Events);
    }

    [Fact]
    public void Reconstruct_IsPure_SameInputProducesEquivalentOutput()
    {
        var timelineJson = LoadFixture("timeline.json");
        var matchJson = LoadFixture("match.json");

        var first = Reconstructor.Reconstruct(timelineJson, matchJson);
        var second = Reconstructor.Reconstruct(timelineJson, matchJson);

        Assert.Equal(first.Events.Count, second.Events.Count);
        Assert.Equal(first.ParticipantFrameSeries.Count, second.ParticipantFrameSeries.Count);
    }
}
```

- [ ] **Step 5: Run**

Run: `dotnet test tests/Clarity.Analysis.Tests/Clarity.Analysis.Tests.csproj`
Expected: all pass (2 pre-existing architecture tests + 6 new).

- [ ] **Step 6: Commit**

```bash
git add tests/Clarity.Analysis.Tests/
git commit -m "test(analysis): unit tests for GameStateReconstructor incl. remade-game edge case"
```

---

## Task 5: Golden-output fixture test pattern

**Files:** `tests/Clarity.Analysis.FixtureTests/GameState/{Fixtures/{match.json,timeline.json},Golden/reconstructed-timeline.golden.json,GameStateReconstructorGoldenTests.cs,README.md}`, `tests/Clarity.Analysis.FixtureTests/Clarity.Analysis.FixtureTests.csproj` (add fixture copy-to-output).

- [ ] **Step 1: Copy the same fixture content** into `GameState/Fixtures/match.json` and `timeline.json` (same content as Task 4 Step 1 — duplicated per-project deliberately, matching the established pattern from Phases 4/5/6 of not sharing fixture files across test project boundaries).

- [ ] **Step 2: Add fixture/golden copy-to-output in the csproj**

```xml
  <ItemGroup>
    <Content Include="GameState\Fixtures\**\*.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </Content>
    <Content Include="GameState\Golden\**\*.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </Content>
  </ItemGroup>
```

- [ ] **Step 3: Write `GameStateReconstructorGoldenTests.cs`**

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;
using Clarity.Analysis.GameState;
using Clarity.Analysis.GameState.Json;

namespace Clarity.Analysis.FixtureTests.GameState;

public sealed class GameStateReconstructorGoldenTests
{
    private static string LoadFile(params string[] relativeParts) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "GameState", .. relativeParts]));

    [Fact]
    public void Reconstruct_FixtureMatch_MatchesGoldenOutput()
    {
        var timelineJson = LoadFile("Fixtures", "timeline.json");
        var matchJson = LoadFile("Fixtures", "match.json");
        var reconstructor = new GameStateReconstructor();

        var result = reconstructor.Reconstruct(timelineJson, matchJson);

        var actualJson = JsonSerializer.Serialize(result, GameStateJsonOptions.Default);
        var goldenJson = LoadFile("Golden", "reconstructed-timeline.golden.json");

        var actualNode = JsonNode.Parse(actualJson);
        var goldenNode = JsonNode.Parse(goldenJson);

        Assert.True(
            JsonNode.DeepEquals(actualNode, goldenNode),
            $"Reconstructed output no longer matches the golden fixture. If this is an intentional " +
            $"reconstruction rule change, regenerate the golden file per GameState/README.md — do not " +
            $"edit it by hand, and get the diff reviewed before committing.\n\nActual:\n{actualJson}");
    }
}
```

(`GameStateJsonOptions.Default` is `public` in `Clarity.Analysis` — reused here rather than reinventing serialization settings for the test, keeping the golden file's shape identical to whatever `AnalysisPipelineOrchestrator` will actually persist.)

- [ ] **Step 4: Write `README.md`**

```markdown
# Golden-output fixture tests

This folder pins `GameStateReconstructor`'s output for a known input to a committed JSON file
("the golden file") and asserts every run reproduces it exactly. Phases 8–13 all follow this same
pattern for their own engines — this is the first one, established here.

## What a golden file is

A golden file is not test *input* — it's a **verified, correct output**, captured once by
actually running the code and hand-checking specific values against the source fixture, then
committed as the pass/fail baseline for every future run. Unlike an ordinary assertion, it pins
the *entire* output shape at once, so it catches accidental changes an assertion-by-assertion test
might miss (a field silently disappearing, an unrelated value shifting) — at the cost of being
opaque about *why* a diff appeared until someone reads it.

## Updating a golden file (only when a reconstruction rule legitimately changes)

1. Confirm the change to `GameStateReconstructor` is intentional and correct — this is a manual
   judgment call, not something the test suite can make for you.
2. Run `GameStateReconstructorGoldenTests` once, capture the new `actualJson` (e.g. temporarily
   `Console.WriteLine`/breakpoint it, or serialize directly in a scratch script), and hand-verify
   the new values against the fixture's raw JSON the same way the original golden file was
   verified (see the Phase 7 completion summary for exactly which values were spot-checked).
3. Overwrite `Golden/reconstructed-timeline.golden.json` with the new output.
4. **The diff in this file must be reviewed by a human before merging.** A golden-file diff is a
   behavior change to every downstream analysis engine — treat it with the same scrutiny as a
   schema migration, not as routine generated output.

Never hand-edit the golden file to make a failing test pass. If the test fails, the reconstructor
either has a real bug (fix the code) or a real intentional change (regenerate per the steps
above) — there is no third option.
```

- [ ] **Step 5: Generate and hand-verify the golden file, then run**

This is a two-pass step, done for real (not hand-authored):

1. Temporarily point the test at writing its output to a scratch file, or run a throwaway one-off program that calls `new GameStateReconstructor().Reconstruct(...)` against the two fixture files and prints `JsonSerializer.Serialize(result, GameStateJsonOptions.Default)`.
2. Hand-verify specific values in that output against the raw `Fixtures/timeline.json`/`match.json` (e.g.: participant 1's champion is "Zed", team 100; frame 1 position for participant 1 is x=5230,y=8760; the CHAMPION_KILL event has killerId=1/victimId=2; the OBJECTIVE_BOUNTY_PRESTART event lands in `UnknownGameEvent` with `Type == "OBJECTIVE_BOUNTY_PRESTART"`). Record exactly which values were checked — this goes in the Phase 7 completion summary verbatim.
3. Save that verified output as `Golden/reconstructed-timeline.golden.json`.
4. Run: `dotnet test tests/Clarity.Analysis.FixtureTests/Clarity.Analysis.FixtureTests.csproj`
   Expected: `GameStateReconstructorGoldenTests` passes.

- [ ] **Step 6: Commit**

```bash
git add tests/Clarity.Analysis.FixtureTests/
git commit -m "test(analysis): establish golden-output fixture test pattern for Game State Reconstruction"
```

---

## Task 6: Persistence — ReconstructedTimeline entity, config, repository, migration

**Files:** `src/Clarity.Persistence/Entities/ReconstructedTimeline.cs`, `Configurations/ReconstructedTimelineConfiguration.cs`, `Repositories/ReconstructedTimelineRepository.cs`, `ClarityDbContext.cs` (modify), generated migration.

- [ ] **Step 1: `Entities/ReconstructedTimeline.cs`**

```csharp
namespace Clarity.Persistence.Entities;

/// <summary>
/// Persistence-only entity (deliberately not in Clarity.Domain — this phase's touch list doesn't
/// include Clarity.Domain, and it's a derived/computed artifact, not a core business entity,
/// matching how raw_match_json/raw_timeline_json stayed off the Match domain entity in Phase 6).
/// One row per match — MatchId is both primary key and the FK to matches.id.
/// </summary>
public sealed record ReconstructedTimeline
{
    public required Guid MatchId { get; init; }
    public required string EngineVersion { get; init; }
    public required string ParticipantFramesJson { get; init; }
    public required string NormalizedEventsJson { get; init; }
    public required DateTimeOffset ComputedAtUtc { get; init; }
}
```

- [ ] **Step 2: `Configurations/ReconstructedTimelineConfiguration.cs`**

```csharp
using Clarity.Domain.Entities;
using Clarity.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class ReconstructedTimelineConfiguration : IEntityTypeConfiguration<ReconstructedTimeline>
{
    public void Configure(EntityTypeBuilder<ReconstructedTimeline> builder)
    {
        builder.ToTable("reconstructed_timelines", "analysis");

        builder.HasKey(r => r.MatchId);
        builder.Property(r => r.MatchId).ValueGeneratedNever();

        builder.Property(r => r.EngineVersion).IsRequired();
        builder.Property(r => r.ParticipantFramesJson).IsRequired().HasColumnType("jsonb");
        builder.Property(r => r.NormalizedEventsJson).IsRequired().HasColumnType("jsonb");
        builder.Property(r => r.ComputedAtUtc).IsRequired();

        builder.HasOne<Match>()
            .WithMany()
            .HasForeignKey(r => r.MatchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
```

- [ ] **Step 3: `Repositories/ReconstructedTimelineRepository.cs`**

```csharp
using Clarity.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IReconstructedTimelineRepository
{
    Task<ReconstructedTimeline?> GetByMatchIdAsync(Guid matchId, CancellationToken cancellationToken = default);
    Task UpsertAsync(ReconstructedTimeline reconstructedTimeline, CancellationToken cancellationToken = default);
}

public sealed class ReconstructedTimelineRepository(ClarityDbContext dbContext) : IReconstructedTimelineRepository
{
    public Task<ReconstructedTimeline?> GetByMatchIdAsync(Guid matchId, CancellationToken cancellationToken = default) =>
        dbContext.ReconstructedTimelines.SingleOrDefaultAsync(r => r.MatchId == matchId, cancellationToken);

    public async Task UpsertAsync(ReconstructedTimeline reconstructedTimeline, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.ReconstructedTimelines
            .SingleOrDefaultAsync(r => r.MatchId == reconstructedTimeline.MatchId, cancellationToken);

        if (existing is null)
        {
            await dbContext.ReconstructedTimelines.AddAsync(reconstructedTimeline, cancellationToken);
        }
        else
        {
            dbContext.ReconstructedTimelines.Entry(existing).CurrentValues.SetValues(reconstructedTimeline);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
```

- [ ] **Step 4: Add the `DbSet` to `ClarityDbContext.cs`**

Add `public DbSet<Entities.ReconstructedTimeline> ReconstructedTimelines => Set<Entities.ReconstructedTimeline>();` alongside the other analysis-schema sets (`PlayerKnowledgeStates`, `DecisionPoints`, `Insights`), with a `using Clarity.Persistence.Entities;` (or fully-qualify to avoid ambiguity — `Match`/`Timeline`/etc. already live in `Clarity.Domain.Entities`, and this new `ReconstructedTimeline` lives in `Clarity.Persistence.Entities`, a different namespace, so no name collision as long as both are referenced explicitly or the new one is qualified).

- [ ] **Step 5: Build**

Run: `dotnet build src/Clarity.Persistence/Clarity.Persistence.csproj`
Expected: succeeds.

- [ ] **Step 6: Generate the migration**

```bash
dotnet ef migrations add AddReconstructedTimelines --project src/Clarity.Persistence --startup-project src/Clarity.Persistence --output-dir Migrations
```

Inspect the generated `Up()` — expect exactly one `CreateTable` for `analysis.reconstructed_timelines` with columns `match_id` (uuid, PK), `engine_version` (text), `participant_frames_json` (jsonb), `normalized_events_json` (jsonb), `computed_at_utc` (timestamp with time zone), plus the FK to `ingestion.matches`. Nothing else should appear in the diff.

- [ ] **Step 7: Commit**

```bash
git add src/Clarity.Persistence/Entities/ src/Clarity.Persistence/Configurations/ReconstructedTimelineConfiguration.cs src/Clarity.Persistence/Repositories/ReconstructedTimelineRepository.cs src/Clarity.Persistence/ClarityDbContext.cs src/Clarity.Persistence/Migrations/
git commit -m "feat(persistence): add ReconstructedTimeline entity, config, repository, migration"
```

---

## Task 7: AnalysisPipelineOrchestrator (Clarity.Worker)

**Files:** `src/Clarity.Worker/Analysis/AnalysisPipelineOrchestrator.cs`, `src/Clarity.Worker/Program.cs` (modify).

- [ ] **Step 1: Write `Analysis/AnalysisPipelineOrchestrator.cs`**

```csharp
using System.Text.Json;
using Clarity.Analysis.GameState;
using Clarity.Analysis.GameState.Json;
using Clarity.Persistence;
using Clarity.Persistence.Entities;
using Clarity.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clarity.Worker.Analysis;

public interface IAnalysisPipelineOrchestrator
{
    /// <summary>Reads a match's raw JSON, reconstructs its timeline, and persists the result. Returns false (logged, not thrown) if the match has no raw JSON yet to reconstruct from.</summary>
    Task<bool> ReconstructAndPersistAsync(Guid matchId, CancellationToken cancellationToken = default);
}

public sealed class AnalysisPipelineOrchestrator(
    ClarityDbContext dbContext,
    IGameStateReconstructor reconstructor,
    IReconstructedTimelineRepository reconstructedTimelineRepository,
    ILogger<AnalysisPipelineOrchestrator> logger) : IAnalysisPipelineOrchestrator
{
    public async Task<bool> ReconstructAndPersistAsync(Guid matchId, CancellationToken cancellationToken = default)
    {
        // IMatchRepository exposes no getter for the raw JSON shadow properties (Phase 6 kept
        // them insert-only and off the public Match entity), and extending it is out of this
        // phase's scope (Persistence changes here are ReconstructedTimeline-only) — querying the
        // shadow properties directly via EF.Property is the pragmatic alternative, same pattern
        // Phase 6's RecurringIngestionScheduler used for IAccountRepository's missing "get all".
        var raw = await dbContext.Matches
            .Where(m => m.Id == matchId)
            .Select(m => new
            {
                RawMatchJson = EF.Property<string?>(m, "RawMatchJson"),
                RawTimelineJson = EF.Property<string?>(m, "RawTimelineJson"),
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (raw?.RawMatchJson is null || raw.RawTimelineJson is null)
        {
            logger.LogWarning("Match {MatchId} has no raw match/timeline JSON to reconstruct from yet.", matchId);
            return false;
        }

        var reconstructed = reconstructor.Reconstruct(raw.RawTimelineJson, raw.RawMatchJson);

        var entity = new ReconstructedTimeline
        {
            MatchId = matchId,
            EngineVersion = GameStateReconstructor.CurrentEngineVersion,
            ParticipantFramesJson = JsonSerializer.Serialize(reconstructed.ParticipantFrameSeries, GameStateJsonOptions.Default),
            NormalizedEventsJson = JsonSerializer.Serialize(reconstructed.Events, GameStateJsonOptions.Default),
            ComputedAtUtc = DateTimeOffset.UtcNow,
        };

        await reconstructedTimelineRepository.UpsertAsync(entity, cancellationToken);

        logger.LogInformation(
            "Reconstructed timeline for match {MatchId}: {SeriesCount} participant series, {EventCount} events.",
            matchId, reconstructed.ParticipantFrameSeries.Count, reconstructed.Events.Count);

        return true;
    }
}
```

- [ ] **Step 2: Wire DI in `Program.cs`**

Add, near the existing `IMatchRepository`/`IMatchIngestionJob` registrations:
```csharp
builder.Services.AddScoped<IReconstructedTimelineRepository, ReconstructedTimelineRepository>();
builder.Services.AddScoped<IGameStateReconstructor, GameStateReconstructor>();
builder.Services.AddScoped<IAnalysisPipelineOrchestrator, AnalysisPipelineOrchestrator>();
```
plus the two new `using` directives (`Clarity.Analysis.GameState;`, `Clarity.Worker.Analysis;`) — `Clarity.Persistence.Repositories` is already imported.

Note: `Clarity.Worker.csproj` already references `Clarity.Analysis` and `Clarity.Persistence` (confirmed in Phase 6's research) — no csproj change needed.

- [ ] **Step 3: Build**

Run: `dotnet build Clarity.sln`
Expected: succeeds.

- [ ] **Step 4: Commit**

```bash
git add src/Clarity.Worker/Analysis/ src/Clarity.Worker/Program.cs
git commit -m "feat(worker): add AnalysisPipelineOrchestrator"
```

---

## Task 8: Full-solution validation

- [ ] **Step 1:** `dotnet build Clarity.sln` — 0 errors, 0 warnings.
- [ ] **Step 2:** `dotnet test Clarity.sln` — `Clarity.Analysis.Tests` (2 architecture + 6 new = 8), `Clarity.Analysis.FixtureTests` (1 golden test), `Clarity.Ingestion.Tests` (unaffected, still 29), all pass. `Clarity.Api.IntegrationTests` — if Docker unavailable, confirm failures are exactly the known `DockerUnavailableException` shape, nothing new (this phase adds no new integration tests there, so the count shouldn't change from Phase 6's baseline).
- [ ] **Step 3:** Re-run `dotnet test tests/Clarity.Analysis.Tests/Clarity.Analysis.Tests.csproj --filter "FullyQualifiedName~DependencyRulesTests"` explicitly and confirm both pass — this is the phase's explicit re-verification ask.
- [ ] **Step 4:** `dotnet format --verify-no-changes` (run `dotnet format` first if needed, then rebuild/re-test).
- [ ] **Step 5:** Confirm the migration applies cleanly — same fallback as prior phases if Docker/Testcontainers is unavailable: `dotnet ef migrations script --project src/Clarity.Persistence --startup-project src/Clarity.Persistence --idempotent` and inspect the generated SQL by eye.
- [ ] **Step 6:** Record, in the completion summary, the exact values spot-checked to hand-verify the golden fixture (Task 5 Step 5), and any event type that landed in `UnknownGameEvent` (`OBJECTIVE_BOUNTY_PRESTART`, from the existing Phase 4 fixture — already known, not a surprise this phase, but still worth naming explicitly per the phase's ask).

## Self-Review Notes

- **Spec coverage:** all 5 implementation steps from the phase prompt map onto a task above. The `Class1.cs`/architecture-test-anchor risk (Task 3 Step 3) is flagged before it's hit, not discovered mid-build.
- **Type consistency:** `GameStateJsonOptions.Default` is the single shared serializer config used by `GameStateReconstructor` (parsing raw JSON), `AnalysisPipelineOrchestrator` (persisting), and `GameStateReconstructorGoldenTests` (verifying) — one options instance, no drift between what's produced and what's compared. `ReconstructedTimeline` name collision between `Clarity.Analysis.GameState.Models.ReconstructedTimeline` (the pure model) and `Clarity.Persistence.Entities.ReconstructedTimeline` (the storage row) is real but harmless — they're never both unqualified in the same file; `AnalysisPipelineOrchestrator` is the one place both are in scope, and it only ever refers to the Persistence one by its short name (constructing `new ReconstructedTimeline { ... }` inside a file whose only `ReconstructedTimeline`-named type import is the Persistence one — verify this doesn't collide with the `Clarity.Analysis.GameState` using directive during implementation; if it does, qualify one side explicitly).
