# Architecture

This document describes the system **as actually built**, not as originally planned — where
implementation diverged from the Project Spec's original intent, that's called out explicitly rather
than glossed over.

## Modular monolith

Clarity is a modular monolith: one C# solution (`Clarity.sln`), nine `src/` projects with a strictly
enforced dependency graph, two runtime processes (`Clarity.Api`, `Clarity.Worker`) sharing that same
codebase and the same Postgres database, plus a separate Next.js frontend and a separate desktop
agent.

```
Clarity.Domain            entities, enums, value objects — dependency-free core
Clarity.Contracts         API request/response DTOs (one folder per feature area)
Clarity.Persistence       EF Core: DbContext, entity configurations, migrations, repositories
Clarity.Analysis          the analysis engines — pure C#, zero web/AI framework dependency
Clarity.Ingestion         Riot API client, account linking, match ingestion, rate limiting
Clarity.ChampionAdvisor   champion fit-score computation and bucketing
Clarity.AiCoach           Anthropic client, guardrails, citation verification
Clarity.Api               ASP.NET Core Web API — composition root, references every other project
Clarity.Worker            Hangfire background process — recurring ingestion + the analysis pipeline
```

`frontend/` (Next.js 16 App Router) talks to `Clarity.Api` over REST/JSON. `desktop/` (a lightweight
.NET tray application, `ClarityAgent`) is the Phase 17 replay-deep-link agent — it exists on disk as
working code but is **not yet part of `Clarity.sln`** or committed to this repository; treat it as a
separate, standalone project until that changes.

## Enforced module boundaries

`tests/Clarity.Analysis.Tests/Architecture/DependencyRulesTests.cs` makes the dependency graph a
build/test failure to violate, not just a convention. It reflects over `Clarity.Analysis`'s compiled
assembly (`Assembly.GetReferencedAssemblies()`) and asserts two things:

1. It never references `Clarity.Api`, `Clarity.Persistence`, or `Clarity.AiCoach`.
2. It never references anything whose assembly name suggests an HTTP client or AI SDK (`Http`,
   `RestSharp`, `Flurl`, `Anthropic`, `OpenAI`, `Azure.AI`, `Microsoft.Extensions.AI`,
   `SemanticKernel`).

This keeps the analysis engines a pure, deterministic, fully unit-testable library — they compute
from data already in memory and never make a network call or invoke an LLM directly. The actual
`.csproj` reference graph, confirmed against the current `ProjectReference` entries:

| Project | References |
|---|---|
| `Clarity.Domain` | — |
| `Clarity.Contracts` | `Clarity.Domain` |
| `Clarity.Persistence` | `Clarity.Domain` |
| `Clarity.Analysis` | `Clarity.Domain` |
| `Clarity.Ingestion` | `Clarity.Domain`, `Clarity.Persistence` |
| `Clarity.ChampionAdvisor` | `Clarity.Domain` |
| `Clarity.AiCoach` | `Clarity.Domain`, `Clarity.Contracts`, `Clarity.Persistence` |
| `Clarity.Api` | `Clarity.Domain`, `Clarity.Analysis`, `Clarity.ChampionAdvisor`, `Clarity.AiCoach`, `Clarity.Ingestion`, `Clarity.Persistence`, `Clarity.Contracts` |
| `Clarity.Worker` | `Clarity.Ingestion`, `Clarity.Analysis`, `Clarity.ChampionAdvisor`, `Clarity.AiCoach`, `Clarity.Persistence`, `Clarity.Domain` |

This matches the Project Spec §21.1 table as originally planned — no drift here.

## Data flow

```
Riot API  →  Clarity.Ingestion  →  Postgres (raw match/timeline JSON)
                                          │
                                          ▼
                          Clarity.Worker's AnalysisPipelineOrchestrator
                                          │
        ┌──────────────┬─────────────────┼─────────────────┬───────────────┐
        ▼              ▼                 ▼                 ▼               ▼
  Reconstruct     Player Knowledge   Decision Engine   Error/Strength   Pattern Engine
  (game state)        Engine        (detect + score)     Engines       (cross-match)
                                                                              │
                                                                              ▼
                                                              Prevention Engine + Root Cause
                                                                              │
                                                                              ▼
                                                                  Clarity.Api (REST) ──► Frontend
                                                                              │
                                                                              ▼
                                                                      Clarity.AiCoach
                                                             (explains already-computed output)
```

## The analysis pipeline, stage by stage (as implemented)

`Clarity.Worker.Analysis.AnalysisPipelineOrchestrator` is the actual orchestration point —
`ReconstructAndPersistAsync` runs per match, `RecomputePatternsForAllPlayersAsync` runs once per
ingestion batch. Each stage below is a real, tested pipeline step; Phase 19 added a
`clarity.analysis.stage_duration` metric (tagged `stage`) around each one, so their real timings are
visible at `/metrics`.

1. **Game State Reconstruction** (`Clarity.Analysis.GameState`) — turns a match's raw Riot API
   match/timeline JSON into a `ReconstructedTimeline`: per-participant frame series (gold, XP, CS,
   level over time) plus a normalized event stream. Pure, deterministic parsing — no inference yet.
2. **Player Knowledge Engine** (`Clarity.Analysis.Knowledge`) — derives what a participant could
   plausibly have known at each moment (`OBSERVED` / `LAST_KNOWN` / `INFERRED` / `UNKNOWN`, sourced
   from vision, events, teammate comms modeling, or inference) from the reconstructed timeline.
3. **Decision Engine** (`Clarity.Analysis.Decisions`) — detects discrete decision points for the
   jungle role (gank, invade, objective contest, recall, reset — the Spec's MVP subset), then scores
   each on observable quality, true-state quality, and confidence, and classifies overall decision
   quality (Critical/Bad/Questionable/Neutral/Good/Excellent).
4. **Error Engine & Strength Engine** (`Clarity.Analysis.Errors`) — classify each decision point's
   errors (taxonomy-coded, e.g. `GankError`) and strengths (e.g. `ObjectiveSecuring`), each carrying
   its own confidence and supporting evidence event IDs.
5. **Pattern Engine** (`Clarity.Analysis.Patterns`) — aggregates errors/strengths across many games
   into recurring patterns (trend, impact, occurrence count), gated on a minimum sample size (10
   analyzed matches by default) below which it returns an explicit "insufficient data" result rather
   than a statistically meaningless pattern.
6. **Prevention Engine & Root Cause Analysis** (`Clarity.Analysis.Prevention`) — for each recurring
   pattern, the deterministic `RootCauseRuleLibrary` checks known evidence ratios (e.g.
   `WavePushProximityRatio`, `NoRecentWardRatio`, `LowGoldResetRatio`) first; only when no
   deterministic rule matches does it fall back to an AI-generated causal hypothesis
   (`Clarity.Worker.Adapters.AiCausalHypothesisAdapter`, via `Clarity.AiCoach`'s Anthropic client).
   When a rule does match, `PreventionRuleGenerator` produces a templated, player-facing prevention
   rule automatically. **As wired today, `AnalysisPipelineOrchestrator` always calls this engine with
   an empty evidence-ratio set**, so the deterministic path — fully implemented and unit-tested in
   isolation — never actually matches in production; every real pattern currently falls straight
   through to the AI fallback (or `Unavailable` if that also fails). Computing real evidence ratios
   upstream from the reconstructed timeline is a Phase 21 follow-up item, not attempted here.

**Champion Advisor** (`Clarity.ChampionAdvisor`, Phase 13) computes fit scores and buckets
(`BestFit`/`Potential`/`Challenge`/`Avoid`) from a champion profile and a player profile — the engine
itself is fully implemented and tested, but **no pipeline stage currently generates real
`ChampionRecommendation` rows from live player data** (that needs a per-match kill/objective/CS/gold
aggregation step nothing in the current pipeline produces yet). `GET /api/v1/champions/recommendations`
honestly serves whatever's already persisted — today, that's empty for a freshly-onboarded player,
rather than fabricating recommendations from data that doesn't exist. Together with the root-cause
evidence-ratio gap above, this is where the as-built system meaningfully diverges from "every
pipeline stage runs end-to-end automatically" — flagged here rather than glossed over, and both are
natural Phase 21 follow-up items.

**AI Coach** (`Clarity.AiCoach`, Phase 15) is not a pipeline stage — it's a read-only layer on top of
whatever the pipeline above has already produced. It retrieves already-materialized structured data
(profile, patterns, strengths, training goals, and — if a specific match is in scope — that match's
decisions/insights), composes an LLM call with a guardrail system prompt, and verifies every citation
in the response against the IDs it was actually given before trusting it — retrying once with a
stricter prompt on failure, and falling back to an explicit "cannot determine" answer (never a
possibly-hallucinated one) if the retry also fails verification.

**Player Knowledge Engine and Decision Engine** are both gated on ingested `Participant` rows existing
for a match — nothing in the current ingestion pipeline populates that table yet (a known, accepted
gap carried since Phase 8), so in a completely fresh deployment with no fixture data these two stages
are documented no-ops that activate automatically once participants are ingested upstream, not a bug
requiring investigation.

**Duo-queue coordination analysis** is explicitly out of MVP scope (`PLAN-DUO-001`, Spec §28b —
post-MVP roadmap). `GET /api/v1/duo/{duoId}/insights` exists as a stable route returning
`501 Not Implemented` so the API contract doesn't change later; no analysis logic sits behind it, and
none should be inferred from its presence.

## Ownership & auth model

Every resource-scoped endpoint (matches, patterns, profile, training goals, accounts) traces back to
a `Player` — the same entity that is now also the login identity (Phase 18: `Player.Email` +
`Player.PasswordHash`, JWT-issued on register/login). `ClarityControllerBase` extracts the caller's
player id from the validated JWT's claims (never a client-supplied header), and every repository call
in every controller filters by that id — see `docs/environment-variables.md` for the JWT signing key
and `docs/troubleshooting.md` for auth-related failure modes.
