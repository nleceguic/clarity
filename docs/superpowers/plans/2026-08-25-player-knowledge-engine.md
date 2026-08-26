# Player Knowledge Engine (Phase 8 / REQ-KNOWLEDGE-001/002) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task.

**Goal:** `PlayerKnowledgeEngine.DeriveKnowledgeStates(ReconstructedTimeline, participantId)` — a pure function computing, per frame timestamp, what the given participant could reasonably have known about the enemy jungler's position, the enemy jungler's summoner spells, and nearby enemy wards — reproducing Spec §13.3's worked example exactly.

## Key research findings (from re-reading Spec §13 directly, `/tmp_spec.txt`)

- **§13.1 taxonomy** (4 states): OBSERVED, LAST_KNOWN, INFERRED, UNKNOWN — already modeled correctly as `Clarity.Domain.Enums.KnowledgeState`. **INFERRED is not implemented this phase** — spec gives it as an illustrative "e.g." (camp-timer reasoning), not a mandatory MVP path, and the worked example never exercises it. Flagged as a scope decision, not silently dropped.
- **§13.2 sources**: Vision (ward + proximity), visible events, self-observation, teammate-shared (latency-gated), cooldown tracking (ESTIMATED, never certain), pings (UNAVAILABLE, never simulated). Already modeled as `Clarity.Domain.Enums.InformationSource`.
- **§13.3 worked example** (must reproduce exactly):
  ```
  REAL: Enemy Jungler river brush 21:04 | Enemy Flash available | Enemy ward tri-bush active
  KNOWLEDGE: Enemy Jungler last seen top lane 18s ago | Enemy Flash UNKNOWN | Enemy ward UNKNOWN
  ```
- **Critical finding, verified against Phase 4's own DTO research**: Riot's Timeline-V5 API has **no event type for summoner-spell casts** (confirmed — none of the 8 modeled event types, nor any Riot documentation found, expose "spell used" timestamps). This means Clarity can *never* observe when an enemy used Flash from Timeline data alone. This isn't a gap in this implementation — it's why the worked example's "Enemy Flash: UNKNOWN" is the *only correct* answer, not an approximation. `CooldownEstimator` is built to correctly compute cooldown math *given* a last-cast timestamp (so it's genuinely testable and reusable), but `PlayerKnowledgeEngine` never has one to give it for an enemy, so it always resolves UNKNOWN there — exactly matching the spec.
- Enemy wards are invisible through fog of war by game design — the correct default for "enemy ward nearby" is UNKNOWN unless the observer or a (latency-gated) teammate has a `WARD_KILL` on that specific ward. This gives a clean, implementable rule matching the worked example.

## Necessary, disclosed deviation: extending Phase 7's `ParticipantFrameSeries`

`JunglerTracker` needs to know *which* participant is the enemy jungler. Riot's raw match JSON already carries this (`teamPosition`, confirmed present in the Phase 4/7 fixture — `"teamPosition": "JUNGLE"` etc.) but Phase 7's `ParticipantFrameSeries` never parsed it. Re-deriving "who's the jungler" heuristically from movement would violate this project's own no-fabrication principle when an authoritative source (Riot's own server-computed `teamPosition`) already exists and is already being read by `GameStateReconstructor`. Adding one field is a smaller, more honest fix than working around it:

- `RawMatchParticipantDto` (Phase 7, `src/Clarity.Analysis/GameState/Raw/`): add `TeamPosition`.
- `ParticipantFrameSeries` (Phase 7, `src/Clarity.Analysis/GameState/Models/`): add `TeamPosition`.
- `GameStateReconstructor.cs`: populate it.
- **No new fixture data needed** — the raw JSON already has the field, Phase 7 just didn't read it.
- Regenerate `tests/Clarity.Analysis.FixtureTests/GameState/Golden/reconstructed-timeline.golden.json` per that folder's own documented process (hand-verify the new field, get it right, commit). Re-run Phase 7's unit tests to confirm nothing else broke.

This is out of the literal "only touch Knowledge" constraint, same as the Program.cs/Domain-entity touches every prior phase needed — disclosed up front, not discovered mid-build.

## Participant-persistence gap (Worker-side resolution, no Persistence schema changes)

`PlayerKnowledgeState.ParticipantId` is a required FK to `ingestion.participants.id` (a `Guid`), but Phase 7 deliberately never populated `ingestion.participants` (that table needs `Participant.AccountId`, itself a required FK to `ingestion.accounts` — populated only for *linked* Clarity users, not arbitrary opponents). Resolution: `AnalysisPipelineOrchestrator` only computes and persists knowledge-states for participants whose `puuid` matches an *already-linked* `Account` (via the existing `IAccountRepository.GetByPuuidAsync`), creating the corresponding `Participant` row on demand via the *existing* `IParticipantRepository.AddAsync`/`GetByMatchIdAsync` (Phase 1/2, zero Persistence changes needed) if one doesn't already exist for that match. This matches the product's actual scope — Clarity computes decision-quality for its own users, not random opponents — and needs no new Persistence surface beyond what's explicitly allowed (`player_knowledge_states` write logic).

## File Structure

```
src/Clarity.Analysis/GameState/Raw/RawMatchDto.cs        (modify — add TeamPosition)
src/Clarity.Analysis/GameState/Models/ParticipantFrameSeries.cs (modify — add TeamPosition)
src/Clarity.Analysis/GameState/GameStateReconstructor.cs  (modify — populate TeamPosition)

src/Clarity.Analysis/Knowledge/
  Models/{ObservationState,SummonerSpell}.cs
  VisionModel.cs
  JunglerTracker.cs
  CooldownEstimator.cs
  TeammateInformationModel.cs
  IPlayerKnowledgeEngine.cs
  PlayerKnowledgeEngine.cs

src/Clarity.Persistence/Repositories/PlayerKnowledgeStateRepository.cs (modify — add AddRangeAsync)

src/Clarity.Worker/Analysis/AnalysisPipelineOrchestrator.cs (modify — knowledge step)

tests/Clarity.Analysis.Tests/Knowledge/{VisionModelTests,JunglerTrackerTests,CooldownEstimatorTests,TeammateInformationModelTests}.cs

tests/Clarity.Analysis.FixtureTests/GameState/Golden/reconstructed-timeline.golden.json (regenerated)
tests/Clarity.Analysis.FixtureTests/Knowledge/{Fixtures/{match,timeline}.json,Golden/knowledge-states.golden.json,PlayerKnowledgeEngineWorkedExampleTests.cs}
```

## Core design decisions

**Region classifier** (documented approximation, like the ward-radius constant): Summoner's Rift has no named-zone API data. Use a diagonal-band heuristic on frame X/Y: `diff = y - x`; `|diff| <= band` → `"RIVER"`; `diff > band` → `"TOP_LANE"`; else `"BOTTOM_LANE"`. Crude but sufficient for MVP and clearly flagged as tunable.

**Vision model**: two mechanisms, both spec-sanctioned by §13.1's "participant in same lane/area, or ward in range":
1. *Frame proximity* — at an exact frame timestamp, if the enemy jungler's position and the observer's (or a teammate's, latency-gated) position are within a proximity radius, that's an OBSERVED fact **valid only at that instant** (no interpolation between frames — Phase 7's own constraint). Immediately after, it decays to LAST_KNOWN.
2. *Ward coverage* — a ward gives continuous OBSERVED coverage of everything within its radius from placement until kill/match-end.

**Jungler death reset**: a `CHAMPION_KILL` event where the tracked enemy jungler is the victim clears all last-known state — tracking resumes fresh from their next real sighting (post-respawn), since "last seen at their death spot" is meaningless for gank-threat reasoning.

**Cooldown estimation**: base cooldown table for the 9 summoner spells (Flash=300s, Ignite=180s, Smite=90s, Exhaust=210s, Teleport=360s, Heal=240s, Barrier=180s, Cleanse=210s, Ghost=180s — approximate, patch-versioned, documented as such) adjusted by a CDR percentage read from participant data if available; `EstimateState(spell, cdrPercent, lastCastTimestamp, now)` returns UNKNOWN when `lastCastTimestamp` is null (always true for enemies, per the finding above) — otherwise ESTIMATED should-be-up/down. **No ultimate cooldown tracking this phase** — explicit `// TODO` comment citing the need for a large patch-versioned per-champion dataset, out of MVP scope; called out again in the completion summary, not silently dropped.

**Teammate sharing**: `TeammateInformationLatencySeconds = 2.5` (documented: Spec §30 Open Question 1 flags this exact assumption for future empirical tuning). A teammate's direct sighting of the enemy jungler at time T only credits the observer starting at T + latency, never before.

**Ping omission**: explicit comment in `PlayerKnowledgeEngine.cs` — deliberate, per Spec §13.2 ("pings: UNAVAILABLE... Clarity explicitly does not simulate ping-based information sharing"), not a missing feature.

**Output granularity**: one `ObservationState` per subject per frame timestamp across the whole match (`"ENEMY_JUNGLER_POSITION"`, `"ENEMY_JUNGLER_<SPELL>"` per equipped spell, `"ENEMY_WARD_NEARBY"` only at timestamps where an actual enemy ward exists within radius of the observer). This matches "derives, per player per timestamp" (pipeline description) and lets any later consumer (Decision Engine, Phase 9) query "what was known at time T" by scanning to the record at/before T.

## Worked-example fixture design

Reuse Phase 4/7's match/timeline fixture shape, extended with:
- Participant 1 (observer, TOP) and participant 6 (enemy jungler, TeamPosition=JUNGLE, TeamId 200) both positioned in the "TOP_LANE" region (e.g. `(3000, 13000)`, where `diff = 10000` clearly exceeds the river band) at frame timestamp `1200000` (20:00) — this is the last frame where the observer has vision of the jungler.
- No further sighting of the jungler before the query timestamp `1218000` (20:18 — 18 seconds after the 20:00 frame, and still before the next frame at 21:00, so nothing else could have updated the observer's knowledge in between). Note: the spec's prose "21:04"/"18s ago" are illustrative rounded figures, not literal millisecond data to reverse-engineer — this fixture reproduces the *pattern* (a real last-known position that decays into "N seconds ago" by query time) with clean, self-consistent numbers, documented as such in the test.
- Enemy jungler has Flash equipped (`summoner1Id: 4`) — resolves UNKNOWN regardless of fixture detail, per the finding above (no cast-event source exists).
- An enemy `WARD_PLACED` event near the observer's later position (tri-bush-equivalent coordinates), never followed by a `WARD_KILL` from the observer or a teammate — resolves UNKNOWN.
- Query: `DeriveKnowledgeStates(reconstructed, participantId: 1)`, then read the records at/nearest `1218000`ms for each of the three subjects, asserting: jungler position = LAST_KNOWN, region "TOP_LANE", secondsAgo 18; Flash = UNKNOWN; ward = UNKNOWN.

---

## Tasks (executed directly given the design above is already fully settled)

1. Extend Phase 7 `ParticipantFrameSeries`/raw DTO with `TeamPosition`; regenerate golden fixture; re-verify Phase 7 tests.
2. `Knowledge/Models/{ObservationState,SummonerSpell}.cs`.
3. `VisionModel.cs` + unit tests.
4. `JunglerTracker.cs` + unit tests (including death-reset).
5. `CooldownEstimator.cs` + unit tests (including the "no signal → UNKNOWN" case and a hypothetical-signal "should be up/down" case).
6. `TeammateInformationModel.cs` + unit tests (latency gate).
7. `IPlayerKnowledgeEngine`/`PlayerKnowledgeEngine.cs` orchestrating all four, with the ping-omission comment.
8. Worked-example fixture + golden test in `Clarity.Analysis.FixtureTests/Knowledge/` — must pass before declaring the phase complete.
9. `IPlayerKnowledgeStateRepository.AddRangeAsync`.
10. `AnalysisPipelineOrchestrator`: resolve linked participants, ensure `Participant` rows, call the engine, map to `PlayerKnowledgeState`, persist.
11. Full-solution validation: build, test (all projects + explicit architecture-test re-run), format.
