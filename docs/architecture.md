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
Clarity.Worker            Hangfire background process — sync/recompute runs, recurring ingestion, the analysis pipeline
```

`frontend/` (Next.js 16 App Router) talks to `Clarity.Api` over REST/JSON. `desktop/` (a lightweight
.NET tray application, `ClarityAgent`) is the Phase 17 replay-deep-link agent — it is committed to this
repository but is **not part of `Clarity.sln`**; build and test it as a separate, standalone project.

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
itself is fully implemented and tested. `Clarity.Worker.Profile.ChampionRecommendationCalculator` runs it
as the last step of every analysis run (see below), from the player profile that
`PlayerProfileCalculator` derives from analyzed matches. `GET /api/v1/champions/recommendations`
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

**Engine versions and reanalysis.** Analysis rows are immutable and every row carries the engine
version that wrote it (Spec §11). `analysis.participant_analyses` records which pair of versions
(decision detector, knowledge engine) analyzed each participant, and a match is pending while any of
its participants has no record for the Worker's current pair (`CurrentAnalysisVersions`). Bumping
`DecisionPointDetector.CurrentEngineVersion` or `PlayerKnowledgeEngine.CurrentEngineVersion` therefore
makes every analyzed match pending again: the hourly job, or the player's next sync, reanalyzes it and
stores the new version's rows next to the old ones. Reads (decisions, knowledge snapshots, patterns,
strengths, profile, coach context) serve only each participant's most recent version; versions are
compared numerically, so `1.10.0` is newer than `1.2.0`. Expect the first hourly job after such a
deploy to take as long as analyzing every stored match once.

**Duo-queue coordination analysis** is explicitly out of MVP scope (`PLAN-DUO-001`, Spec §28b —
post-MVP roadmap). `GET /api/v1/duo/{duoId}/insights` exists as a stable route returning
`501 Not Implemented` so the API contract doesn't change later; no analysis logic sits behind it, and
none should be inferred from its presence.

## Asynchronous sync and analysis runs

Linking an account, `POST /api/v1/accounts/{id}/ingest` ("sync") and `POST /api/v1/analysis/run`
return immediately. The work runs in `Clarity.Worker`, and the frontend polls its progress.

```
Api                                     Postgres                            Worker
POST /accounts/{id}/ingest ──► analysis.analysis_runs (Queued) ◄──── AnalysisRunJob writes progress
  202 + Location                hangfire.job (IAnalysisRunJob) ──────► Hangfire server picks it up
GET /analysis/{id} ◄─────────── analysis.analysis_runs
```

- **Api** (`Services/AnalysisRunScheduler`) checks ownership, inserts the run as `Queued` and enqueues
  `Clarity.Ingestion.Runs.IAnalysisRunJob` with `IBackgroundJobClient` into the Worker's Hangfire storage
  (same database, same serializer settings). The Api runs no Hangfire server. The job interface lives
  in `Clarity.Ingestion` because both processes reference it and Hangfire stores its type name:
  moving or renaming it strands queued jobs.
- **Worker** (`Jobs/AnalysisRunJob`) executes the run and writes its state after every match and step.
- **One active run per scope.** Partial unique indexes allow one `Queued`/`Fetching`/`Analyzing` run per
  account, and one active `Recompute` run per player. A second request gets the existing run (`202`
  with its id). A run whose `updated_at_utc` is older than 30 minutes is treated as lost (job dropped,
  worker gone past Hangfire's retries): the next request marks it `Failed`/`Interrupted` and starts a
  new one. A live run writes progress far more often than that. A job whose run was marked interrupted
  stops at its next progress write, because writes only apply while the run is still active.

### Run kinds and steps

| Kind | Trigger | Steps |
|---|---|---|
| `Sync` | link, `POST /accounts/{id}/ingest?count=N` (default 20) | fetch match ids → fetch match + timeline per new match → analyze pending matches → profile → patterns → champion recommendations |
| `Recompute` | `POST /analysis/run` | analyze pending matches of all the player's accounts → profile → patterns → champion recommendations |

"Analyze" is `AnalysisPipelineOrchestrator.ReconstructAndPersistAsync` (reconstruct → knowledge →
decisions → errors/strengths) for every stored match in which one of the run's accounts has a
participant with no analysis rows yet. That also picks up matches an earlier run failed to analyze.
"Patterns" covers patterns, root causes and prevention rules
(`RecomputePatternsForPlayerAsync`, in the player's preferred locale). A `Sync` that analyzed nothing
new skips the three player-level steps.

### State machine

```
            ┌──────────── (Recompute) ─────────────┐
            │                                      ▼
 Queued ──► Fetching ─────────────────────────► Analyzing ──► Completed
   │           │  FetchingMatchList              AnalyzingMatches     │
   │           │  FetchingMatches                ComputingProfile     ├─► PartiallyCompleted
   │           │                                 ComputingPatterns    │
   │           │                                 ComputingChampionRecommendations
   │           ▼                                      │               └─► Failed (AllMatchesFailed)
   └────────► Failed ◄───────────────────────────────┘
```

- `Completed`: nothing failed.
- `PartiallyCompleted`: at least one match failed to fetch (Riot error, network error, timeout,
  unparseable payload) or to analyze, or a player-level step threw. Each failure is recorded in
  `failures` (`stage` + `riotMatchId`) and the run moves on. A failed fetch stores nothing, so the
  next sync fetches it again; a failed analysis leaves the match pending for the next run.
- `Failed`, with `error_code`: `AccountNotFound`, `RiotApiUnavailable` / `RiotDataUnreadable` (the match
  id list itself could not be fetched), `RiotApiKeyRejected` (Riot answered 401/403 to any call; the
  batch stops instead of failing every match), `AllMatchesFailed` (every match the run touched failed),
  `Interrupted`, `EnqueueFailed`, `Internal`.
- Worker shutdown: the job rethrows the cancellation, the run stays active and Hangfire runs the job
  again on the next start. Re-execution resets the counters and starts from the first step. That is
  safe: ingestion skips stored matches and analysis skips analyzed participants.

### Endpoint contract

`POST /api/v1/accounts/{id}/ingest?count=20` → `401` no token, `404` unknown account, `403` another
player's account, otherwise:

```http
HTTP/1.1 202 Accepted
Location: /api/v1/analysis/01939c2e-7a51-7c3e-9a0b-5f0c1d2e3f40

{ "runId": "01939c2e-7a51-7c3e-9a0b-5f0c1d2e3f40", "accountId": "01939c2e-…", "kind": "Sync",
  "status": "Queued", "currentStep": null, "matchesTotal": null, "matchesFetched": 0,
  "matchesSkipped": 0, "matchesToAnalyze": null, "matchesAnalyzed": 0, "matchesFailed": 0,
  "failures": [], "errorCode": null, "errorSummary": null, "createdAtUtc": "2026-12-15T15:02:11Z",
  "startedAtUtc": null, "updatedAtUtc": "2026-12-15T15:02:11Z", "completedAtUtc": null }
```

`POST /api/v1/accounts/link` returns `200` as before, plus `analysisRunId`. That id is null only if
the run could not be queued; the link still succeeded. `POST /api/v1/analysis/run` returns `202` with
the same body and `kind: "Recompute"` (`accountId` and `matchesTotal` null).

`GET /api/v1/analysis/{id}` → `401`, `404` unknown run, `403` another player's run, otherwise `200`
with the same shape. Mid-run and after a partial failure:

```json
{ "status": "Analyzing", "currentStep": "AnalyzingMatches", "matchesTotal": 20, "matchesFetched": 18,
  "matchesSkipped": 1, "matchesToAnalyze": 18, "matchesAnalyzed": 7, "matchesFailed": 1,
  "failures": [{ "stage": "FetchMatch", "riotMatchId": "EUW1_7212345678" }], "errorCode": null,
  "errorSummary": null, "…": "…" }

{ "status": "PartiallyCompleted", "currentStep": null, "matchesFailed": 1,
  "errorSummary": "1 match(es) couldn't be processed; they will be retried on the next sync.", "…": "…" }
```

Progress: while `Fetching`, `matchesFetched + matchesSkipped + fetch failures` grows to `matchesTotal`
(`matchesFetched` counts matches stored before this run too). While analyzing, `matchesAnalyzed +
analysis failures` grows to `matchesToAnalyze`. `matchesTotal` and `matchesToAnalyze` stay `null` until
known, rather than guessed. `errorSummary` is localized from `X-Locale` at read time; `errorCode` and
`failures[].stage` are stable codes for the frontend.

### Rate limiting and duration

Only the Worker calls Riot's match endpoints, through its single `TokenBucketLimiter` (dev-key defaults:
20 requests/1 s and 100 requests/120 s). The Api no longer registers a limiter; account linking's three
lookups (account, summoner, league) were never throttled and still aren't. A 20-match sync with no
stored matches costs 1 + 2×20 = 41 requests, inside one 120 s window, so a single run is not
throttled. Back-to-back runs (several accounts, or the hourly job) exhaust the long window. After
that, the limiter admits about 0.83 requests/s, roughly 50 s per 20 matches, and the progress
counters move at that pace. `AnalysisRunJobIntegrationTests` runs a 20-match sync against the
fixture fakes (no network latency, real limiter, real pipeline, Postgres in a container) in about
12 s, almost all of it analysis.

### Known limitations

- The hourly `RecurringIngestionScheduler` still ingests and analyzes outside this mechanism, with no
  run record.

### Concurrency

Two Postgres session-level advisory locks (`Clarity.Persistence.Locking`) serialize the work that the
hourly job and analysis runs can start on the same rows:

- `analysis:match:{matchId}`, held by `ReconstructAndPersistAsync` for the whole match. The "skip
  participants that already have analysis rows" check is not atomic, so without it two writers could
  both see no rows and insert both sets.
- `analysis:player:{playerId}`, held by a run around its profile, patterns and champion recommendation
  steps, and by the hourly job around each player's pattern recomputation. Two syncs for two accounts
  of the same player wait for each other instead of colliding on the same upserts.

A second writer waits instead of failing. The lock lives on the DbContext's connection, so it is
released if the worker dies.

## Ownership & auth model

Every resource-scoped endpoint (matches, patterns, profile, training goals, accounts) traces back to
a `Player` — the same entity that is now also the login identity (Phase 18: `Player.Email` +
`Player.PasswordHash`, JWT-issued on register/login). `ClarityControllerBase` extracts the caller's
player id from the validated JWT's claims (never a client-supplied header), and every repository call
in every controller filters by that id — see `docs/environment-variables.md` for the JWT signing key
and `docs/troubleshooting.md` for auth-related failure modes.
