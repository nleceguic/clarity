# CLARITY — MASTER IMPLEMENTATION PLAN

**Document type:** Master Implementation Plan (execution companion to `clarity-technical-specification.pdf`)
**Audience:** Solo backend developer, executing with Claude Code as the implementation agent
**Status:** Draft v1.0 — ready to execute from Phase 0
**Source of truth for product/architecture decisions:** the Project Spec (`Clarity — Technical Product Specification`). This plan does not redefine architecture; it sequences its implementation.

> **How to read this document.** It is organized so that any single Phase can be handed to Claude Code as one working session. Each Phase leaves the repository in a compiling, tested, runnable state. Each Feature section is the detailed "how" for the Phase(s) that implement it. Section 7 is a chronological index of every Claude Code prompt in the document — the canonical prompt text lives inside each Phase/Feature section and is not duplicated verbatim a second time, to keep this document navigable; Section 7 links back to it by anchor.

---

## Table of Contents

1. [Executive Summary](#1-executive-summary)
2. [Implementation Strategy](#2-implementation-strategy)
3. [Requirement Coverage Matrix](#3-requirement-coverage-matrix)
4. [Repository Bootstrap (Phase 0)](#4-repository-bootstrap-phase-0)
5. [Architecture Implementation (Phases 1–3)](#5-architecture-implementation-phases-1-3)
6. [Feature-by-Feature Implementation (Phases 4–17)](#6-feature-by-feature-implementation-phases-4-17)
7. [Claude Code Prompts — Chronological Index](#7-claude-code-prompts--chronological-index)
8. [Testing Roadmap](#8-testing-roadmap)
9. [Security Roadmap](#9-security-roadmap)
10. [Infrastructure & DevOps](#10-infrastructure--devops)
11. [Observability](#11-observability)
12. [Documentation](#12-documentation)
13. [Git Strategy](#13-git-strategy)
14. [Final Integration Phase (Phase 21)](#14-final-integration-phase-phase-21)
15. [Definition of Done](#15-definition-of-done)
16. [Master Execution Order](#16-master-execution-order)

**Phase index at a glance:** 0 Bootstrap · 1 Domain · 2 Persistence · 3 Infra/CI baseline · 4 Riot API client · 5 Account linking · 6 Rate limiter + match ingestion · 7 Game state reconstruction · 8 Player Knowledge Engine · 9 Decision Engine · 10 Error & Strength Engines · 11 Pattern Engine · 12 Prevention Engine & Root Cause · 13 Champion Advisor · 14 API layer · 15 AI Coach · 16 Frontend · 17 Desktop Agent · 18 Security hardening · 19 Observability & CI/CD hardening · 20 Documentation · 21 Final Integration & Audit.

---

## 1. Executive Summary

**What is Clarity.** Clarity is a decision-quality coaching platform for League of Legends. It ingests a player's ranked match history via the official Riot Games API, reconstructs what the player could plausibly have known at each moment (the Player Knowledge Engine), detects discrete decision points, scores each one on three independent axes (observable quality, true-state quality, counterfactual value), classifies recurring errors and strengths across many games, traces root causes, generates personalized prevention rules, and recommends champions that fit the player's demonstrated skill and style profile — not generic tier-list winrate. An AI Coach layer sits strictly on top of this already-structured output and is only permitted to explain it, never to invent classifications the deterministic engines did not already produce.

**Problem it solves.** Existing tools (stat sites, AI-coaching apps) either show aggregate numbers with no causal story, or generate single-game, outcome-anchored commentary. None separate decision quality from outcome, and none explicitly model the player's own information state at the moment of a decision. Clarity's entire technical differentiation is built around closing that gap.

**Core functional scope (MVP).** Account linking and match ingestion; deterministic game-state reconstruction; the Player Knowledge Engine; the Decision Engine (jungle-role decision types); the Error and Strength Engines; the Pattern Engine; the Prevention Engine with root-cause analysis; the Champion Advisor; the AI Coach; a REST API; a Next.js dashboard and match-report UI with interactive timeline; a thin desktop agent for opportunistic replay deep-linking; and the security, observability, testing, and CI/CD scaffolding needed to run all of this in production on the developer's self-hosted infrastructure.

**Architecture (as fixed by the Project Spec, not renegotiated here).** A modular monolith in C# / .NET 9 (ASP.NET Core API + a separate `Clarity.Worker` background process), PostgreSQL 16 as the single source of truth, Redis for caching/queueing/rate-limit counters, a pure C# `Clarity.Analysis` library with zero web/AI framework dependency, an LLM-backed `Clarity.AiCoach` module that only ever reads already-materialized structured insights, a Next.js/TypeScript frontend, and Docker Compose deployment on the developer's existing Ubuntu server with GitHub Actions CI/CD.

**Expected result at the end of this plan.** A fully implemented, tested, documented, production-ready Clarity MVP matching the Definition of Done in Section 27 of the Project Spec and Section 15 of this plan: every P0/P1 requirement implemented and covered by tests, the full pipeline (ingest → reconstruct → knowledge → decide → classify → pattern → prevent → recommend → explain) running end-to-end on real linked accounts, CI green on every merge, and a Senior-Engineer-level final audit (Phase 20) signed off.

---

## 2. Implementation Strategy

### 2.1 Order of phases and why

Phases follow strict dependency order, not the narrative order of the Project Spec's brief. Nothing is implemented against a component that does not yet exist in the repository. The order is:

`Bootstrap → Domain → Persistence → Infra/CI baseline → Ingestion → Game State → Knowledge Engine → Decision Engine → Error/Strength Engines → Pattern Engine → Prevention Engine → Champion Advisor → API layer → AI Coach → Frontend → Desktop Agent → Security hardening pass → Observability pass → CI/CD hardening → Documentation → Final Integration & Audit`

This mirrors the Project Spec's own Roadmap (Section 28) but splits several of its phases into smaller, independently-testable sub-phases per the instruction "si una fase sería demasiado grande, divídela" — e.g. the Spec's "Phase 1 — Data Ingestion" becomes three plan-phases here (client wrapper, rate limiter, ingestion job), because each has its own test surface and its own failure mode.

### 2.2 Dependencies between phases

- **Domain (Phase 1)** has zero dependencies and blocks everything else — every other module references `Clarity.Domain` entities.
- **Persistence (Phase 2)** depends on Domain; Ingestion, Analysis, and API all depend on Persistence being migratable and testable via Testcontainers.
- **Ingestion (Phases 4–6)** must be complete and passing contract tests before **Game State Reconstruction (Phase 7)** starts, because the reconstruction module consumes persisted raw Timeline payloads, not live API calls.
- **Player Knowledge Engine (Phase 8)** depends on Game State Reconstruction. **Decision Engine (Phase 9)** depends on the Knowledge Engine. **Error/Strength Engines (Phase 10)** depend on the Decision Engine's output shape. **Pattern Engine (Phase 11)** depends on persisted Error/Strength records existing across ≥1 analyzed match. **Prevention Engine (Phase 12)** depends on Pattern Engine output.
- **Champion Advisor (Phase 13)** depends on the player performance/style profile, which in turn depends on the Decision Engine (style signals) and raw Match-V5 stats (performance signals) — it does **not** depend on Pattern/Prevention.
- **API layer (Phase 14)** depends on every read-side module it exposes existing and being unit-tested; it is intentionally implemented *after* the analysis engines rather than API-first, because the Project Spec's endpoint contracts are derived from already-implemented DTOs, not the other way around.
- **AI Coach (Phase 15)** depends on the API layer's structured Insight/Pattern/Decision DTOs being stable, per the Project Spec's explicit architectural rule that the AI Coach only ever sees materialized structured output.
- **Frontend (Phase 16)** depends on the API layer. **Desktop Agent (Phase 17)** is independent of the frontend and can be built any time after Ingestion, but is sequenced late because it is P2 priority.
- **Security, Observability, and CI/CD hardening passes (Phases 18–19)** are deliberately *not* deferred entirely to the end — baseline versions of each are established in Phase 3 (bootstrap) and Phase 6 (ingestion, where the Riot key is first handled) — but a dedicated hardening phase closes gaps before Final Integration.

### 2.3 What must be "done" before starting the next phase

Every phase ends with an explicit **Exit Criteria** checklist (build succeeds, tests pass, specific REQ IDs satisfied, no architecture-test violations). No phase is considered started until the previous phase's Exit Criteria are all green. This is enforced procedurally, not just documented: Phase prompts to Claude Code explicitly instruct it to run the previous phase's test suite before beginning new work, and to stop and report if it fails.

### 2.4 Commit philosophy

- **Conventional Commits** (`feat:`, `fix:`, `test:`, `refactor:`, `chore:`, `docs:`, `ci:`), scoped to the module touched, e.g. `feat(analysis): add player knowledge state reconstruction`.
- One logical change per commit. A phase typically produces 3–12 commits, not one giant commit.
- Every commit that touches `Clarity.Analysis` classification logic includes its test in the **same** commit — never a follow-up "add tests" commit.
- No AI-authorship traces: no `Co-Authored-By: Claude`, no AI-flavored comment boilerplate, no unreviewed AI-generated filler in README/docs. `CLAUDE.md` and any agent-scratch files are excluded via `.git/info/exclude`, never the versioned `.gitignore`.
- See [Section 13](#13-git-strategy) for the full branching/merge policy.

### 2.5 Testing philosophy

- **Test-first for deterministic logic.** Every rule in `Clarity.Analysis` (Knowledge, Decision, Error, Pattern, Prevention engines) is written test-first or, at minimum, ships with its unit test in the same commit — never after.
- **Fixture/golden-output tests are the real safety net.** A curated, hand-reviewed set of anonymized real matches is established in Phase 7 and extended through every analysis-engine phase; any diff against a golden output blocks merge until explicitly reviewed and re-approved.
- **The false-positive regression suite (Phase 9) is a merge-blocking CI gate from the moment it exists**, not an optional nightly job.
- **Integration tests use Testcontainers + real PostgreSQL**, never a mocked repository layer, for anything touching persistence.
- **The AI Coach has its own evaluation harness (Phase 15)**, separate from unit/integration tests, scoring hallucination and confidence-calibration as a tracked regression metric.
- Full testing cadence (what to run when) is defined in [Section 8](#8-testing-roadmap).

### 2.6 How to use Claude Code during development

- Each Phase/Feature section below ends with a **Claude Code Prompt** block. Copy it verbatim into Claude Code.
- Every prompt begins by instructing Claude Code to inspect the current repository state before writing anything — this is non-negotiable and appears in every single prompt in this document, not just the first one, because the repository changes between sessions.
- Every prompt explicitly scopes what Claude Code may create/modify, forbids scope creep into future phases, forbids unnecessary new dependencies, and ends by requiring a summary of changes plus any open questions/decisions needing human input.
- Follow the Superpowers-style loop already standard for this developer's other projects for any prompt marked **[complex]**: brainstorm → spec → plan → TDD → subagent execution → review → squash-merge. Prompts marked **[direct]** are small/mechanical enough to run as a single Claude Code turn without the full loop.

---

## 3. Requirement Coverage Matrix

Legend — **Status**: `Pending` (not yet started, default state for this document) · `In Progress` · `Done`. This column is intentionally left as `Pending` throughout this document; it is a working checklist to update during execution, not a report of already-completed work.

IDs prefixed `REQ-` are taken verbatim from the Project Spec's master requirement table (Section 6) and per-chapter requirement records. IDs prefixed `PLAN-` are additional requirements this plan introduces because the Project Spec describes the functionality narratively (Strength Engine, Root Cause Analysis, Dashboard, Observability, CI/CD, Documentation) without assigning it a formal `REQ-` code — each is traceable to the specific Project Spec section it derives from.

| ID | Requirement | Phase | Implementation | Tests | Status |
|---|---|---|---|---|---|
| REQ-DATA-001 | Riot ID → PUUID resolution & account linking | 5 | `Clarity.Ingestion.AccountLinking`, `AccountsController` | Unit (resolver) + Integration (endpoint) | Pending |
| REQ-DATA-002 | Ingest last N ranked matches + timelines | 6 | `Clarity.Ingestion.MatchIngestionJob`, `Clarity.Worker` | Unit + Contract (fixture Riot responses) + Integration | Pending |
| REQ-DATA-003 | Rate-limit-aware ingestion queue with backoff | 6 | `Clarity.Ingestion.RateLimiting.TokenBucketLimiter` | Unit (limiter math) + Integration (simulated 429) | Pending |
| REQ-REPLAY-001 | Best-effort replay deep-link (patch-gated) | 17 | `desktop/ClarityAgent` | Unit (file resolution) + Manual E2E | Pending |
| REQ-KNOWLEDGE-001 | Reconstruct player knowledge state at any timestamp | 8 | `Clarity.Analysis.Knowledge.PlayerKnowledgeEngine` | Unit + Fixture/golden-output | Pending |
| REQ-KNOWLEDGE-002 | Enemy jungler last-seen tracking | 8 | `Clarity.Analysis.Knowledge.JunglerTracker` | Unit + Fixture/golden-output | Pending |
| REQ-DEC-001 | Decision point detection (jungle role, MVP set) | 9 | `Clarity.Analysis.Decisions.DecisionPointDetector` | Unit + Fixture/golden-output | Pending |
| REQ-DEC-002 | Three-level decision evaluation | 9 | `Clarity.Analysis.Decisions.DecisionScorer` | Unit + Fixture + False-positive regression suite | Pending |
| REQ-ERROR-001 | Error taxonomy classification with evidence | 10 | `Clarity.Analysis.Errors.ErrorClassifier` | Unit + Fixture/golden-output | Pending |
| PLAN-STRENGTH-001 | Strength detection mirroring Error Engine (Spec §11) | 10 | `Clarity.Analysis.Errors.StrengthClassifier` | Unit + Fixture/golden-output | Pending |
| REQ-PATTERN-001 | Cross-match recurring pattern detection | 11 | `Clarity.Analysis.Patterns.PatternEngine` | Unit + Integration (multi-match aggregation) | Pending |
| PLAN-ROOTCAUSE-001 | Root cause chain (Symptom→Pattern→Cause→Root Cause) (Spec §17.1) | 12 | `Clarity.Analysis.Prevention.RootCauseEngine` | Unit + Fixture | Pending |
| REQ-PREVENTION-001 | Rule generation from recurring pattern | 12 | `Clarity.Analysis.Prevention.PreventionRuleGenerator` | Unit + Integration | Pending |
| PLAN-PREVENTION-002 | Training goal tracking & rule retirement (Spec §17.2) | 12 | `Clarity.Analysis.Prevention.TrainingGoalTracker` | Unit + Integration | Pending |
| REQ-CHAMPION-001 | Champion Fit Score (style + skill profile match) | 13 | `Clarity.ChampionAdvisor.FitScoreEngine` | Unit + Fixture (reference dataset) | Pending |
| PLAN-API-READ-001 | Match/report/timeline/decisions/insights read endpoints | 14 | `Clarity.Api.Controllers.MatchesController`, etc. | Integration (Testcontainers) | Pending |
| PLAN-API-PROFILE-001 | Player profile/patterns/strengths/progress endpoints | 14 | `Clarity.Api.Controllers.PlayerController` | Integration | Pending |
| REQ-API-001 | Public REST API surface (full contract) | 14 | `Clarity.Api` (all controllers) + OpenAPI spec | Integration + Contract (OpenAPI diff) | Pending |
| REQ-AI-001 | AI Coach Q&A over structured insights only | 15 | `Clarity.AiCoach.CoachService` + guardrail evaluators | Unit (guardrails) + Eval harness | Pending |
| REQ-UI-001 | Match report + interactive timeline | 16 | `frontend/app/matches/[id]` | Component + E2E (Playwright) | Pending |
| PLAN-DASHBOARD-001 | Main dashboard (winrate, decision quality, foci, patterns) (Spec §25) | 16 | `frontend/app/dashboard` | Component + E2E | Pending |
| PLAN-CHAMPION-UI-001 | Champion Advisor UI (bucketed recommendations) | 16 | `frontend/app/champions` | Component + E2E | Pending |
| PLAN-TRAINING-UI-001 | Training mode UI (current focus, goal tracking) | 16 | `frontend/app/training` | Component + E2E | Pending |
| REQ-SEC-001 | Riot API key isolation & secrets management | 3, 18 | Docker secrets, `Clarity.Ingestion` config binding | Integration (secret not in logs/response) + manual audit | Pending |
| PLAN-SEC-AUTH-001 | JWT authentication & account ownership scoping | 18 | `Clarity.Api.Auth` | Integration | Pending |
| PLAN-SEC-RATELIMIT-001 | Per-user API rate limiting (distinct from Riot's own) | 18 | ASP.NET Core rate limiting middleware | Integration | Pending |
| PLAN-OBS-001 | Structured logging, metrics, health checks (Spec implicit; industry-standard NFR) | 19 | Serilog + `/health`, `/health/ready` | Integration (health endpoint) | Pending |
| PLAN-CI-001 | CI/CD pipeline: build, test, quality gates | 3, 19 | `.github/workflows/*` | Pipeline run itself is the test | Pending |
| PLAN-DOCS-001 | README, API docs, architecture docs, guides | 20 | `docs/`, root `README.md` | Manual review checklist | Pending |
| PLAN-ARCHTEST-001 | Enforced module dependency rules (Spec §21.1) | 1 | `Clarity.Analysis.Tests` architecture test | Unit (dependency-graph assertion) | Pending |
| PLAN-DUO-001 | Duo-queue coordination analysis (V1, out of MVP scope) | — | Not part of this plan (post-MVP; see Spec §28b) | — | Deferred |

> **Coverage audit note:** every P0/P1 requirement in the Project Spec's Section 6 master table is represented above. `PLAN-DUO-001` (duo-queue) is explicitly out of MVP scope per the Spec's own Section 28 roadmap (it is V1) and is listed here only so it is not silently forgotten — it must **not** be implemented as part of this plan's Phases 0–20.

---

## 4. Repository Bootstrap (Phase 0)

### 4.1 What & why

Before any feature code exists, the repository needs a structure that matches the Project Spec's directory layout (§21) exactly, a solution file wiring together empty-but-real projects (so dependency rules can be enforced from commit #1), baseline tooling (formatting, linting, EditorConfig), and a CI skeleton that runs on an empty solution — so that every subsequent phase adds to a pipeline that already works, rather than bolting CI on at the end.

### 4.2 Structure to create

```
clarity/
├── .editorconfig
├── .gitignore
├── .git/info/exclude          # local-only excludes: CLAUDE.md, agent scratch files
├── README.md
├── LICENSE
├── Clarity.sln
├── Directory.Build.props      # shared MSBuild settings (nullable, warnings-as-errors, etc.)
├── src/
│   ├── Clarity.Domain/
│   ├── Clarity.Analysis/
│   ├── Clarity.ChampionAdvisor/
│   ├── Clarity.AiCoach/
│   ├── Clarity.Ingestion/
│   ├── Clarity.Persistence/
│   ├── Clarity.Contracts/
│   ├── Clarity.Api/
│   └── Clarity.Worker/
├── frontend/                  # scaffolded in Phase 16, placeholder only here
├── desktop/                   # scaffolded in Phase 17, placeholder only here
├── infrastructure/
│   ├── docker-compose.yml
│   ├── docker-compose.override.yml
│   ├── migrations/            # populated from Phase 2 onward
│   └── github-actions/        # or .github/workflows directly, see 4.4
├── tests/
│   ├── Clarity.Domain.Tests/
│   ├── Clarity.Analysis.Tests/
│   ├── Clarity.Analysis.FixtureTests/
│   ├── Clarity.Api.IntegrationTests/
│   └── Clarity.AiCoach.Evals/
└── docs/
    ├── architecture.md
    ├── setup-guide.md
    ├── development-guide.md
    ├── environment-variables.md
    ├── deployment-guide.md
    └── troubleshooting.md
```

### 4.3 `.gitignore` / secrets hygiene

- Standard .NET/Node `.gitignore` (bin/, obj/, node_modules/, .env*, *.user).
- `CLAUDE.md` (and any Superpowers-workflow scratch artifacts) excluded via `.git/info/exclude`, **not** the versioned `.gitignore` — per the developer's standing convention, this keeps the exclusion local-only rather than a repository-visible statement about AI tooling.
- `appsettings.Development.json` and `.env` are gitignored; `appsettings.json` and `.env.example` are committed with placeholder values only.

### 4.4 Initial dependencies

- .NET 9 SDK, xUnit, FluentAssertions (or plain xUnit asserts — pick one and be consistent; **decision: plain xUnit `Assert` + a small custom assertion helper for confidence/score ranges**, to avoid an extra dependency for a single-developer project), Testcontainers.PostgreSql (added in Phase 2, not yet).
- `dotnet format` for formatting (built into the SDK, no extra package).
- Node 20 LTS + npm for the frontend (installed in Phase 16, but `package.json` root placeholder can wait).

### 4.5 CI skeleton

`.github/workflows/ci.yml` with a single job that: checks out, sets up .NET 9, restores, builds, runs `dotnet test` (passes vacuously on empty test projects), runs `dotnet format --verify-no-changes`. This is intentionally minimal in Phase 0 — Phase 19 hardens it with quality gates, coverage thresholds, and Docker build validation.

### 4.6 Files / components created

`Clarity.sln`, nine empty `src/*.csproj` projects wired into the solution with **no project-to-project references yet** (those are added in Phase 1 alongside the architecture test that enforces them), five empty `tests/*.csproj` projects referencing xUnit, `Directory.Build.props` (nullable reference types enabled, `TreatWarningsAsErrors=true` for `src/`, relaxed for `tests/`), `.editorconfig`, `.gitignore`, root `README.md` (placeholder, filled properly in Phase 20), `docker-compose.yml` skeleton (Postgres + Redis services only, app services added as they're built), `.github/workflows/ci.yml`.

### 4.7 How to verify this phase is correct

```bash
dotnet build Clarity.sln            # succeeds, zero projects have real code yet
dotnet test Clarity.sln             # succeeds, 0 tests run (vacuous pass, not a failure)
dotnet format --verify-no-changes   # succeeds
docker compose -f infrastructure/docker-compose.yml up -d postgres redis
docker compose ps                   # both containers healthy
git log --oneline                   # commits follow Conventional Commits
```

### 4.8 Exit criteria (must be true before Phase 1 starts)

- [ ] Repository structure matches §4.2 exactly.
- [ ] `dotnet build` and `dotnet test` succeed on the empty solution.
- [ ] CI workflow runs green on the initial push.
- [ ] Postgres + Redis containers start via Docker Compose and pass a basic `docker compose ps` health check.
- [ ] No secrets, connection strings, or API keys committed anywhere (verify with `git log -p | grep -i` sweep for common secret patterns).

### 4.9 Claude Code Prompt — Phase 0

```
PHASE 0 — REPOSITORY BOOTSTRAP

You are setting up the initial repository structure for Clarity, a League of
Legends decision-quality coaching platform. This is a brand-new / near-empty
repository.

Before making any changes:
1. Inspect the current repository root and confirm what already exists (it
   may be completely empty, or may already contain a partial structure —
   check before assuming).
2. Do not overwrite any existing file without first showing me its current
   content and asking for confirmation, unless it is trivially a placeholder.

Your task — create exactly this structure (see the Master Implementation
Plan, Section 4.2, for the full tree):
- A .NET 9 solution `Clarity.sln` referencing nine projects under `src/`:
  Clarity.Domain, Clarity.Analysis, Clarity.ChampionAdvisor, Clarity.AiCoach,
  Clarity.Ingestion, Clarity.Persistence, Clarity.Contracts, Clarity.Api
  (ASP.NET Core Web API project type), Clarity.Worker (Worker Service
  project type). All except Clarity.Api and Clarity.Worker are plain class
  libraries. Do NOT add project references between them yet — that happens
  in Phase 1 together with an architecture test that enforces the allowed
  dependency graph.
- Five xUnit test projects under `tests/`: Clarity.Domain.Tests,
  Clarity.Analysis.Tests, Clarity.Analysis.FixtureTests,
  Clarity.Api.IntegrationTests, Clarity.AiCoach.Evals. Each references only
  the corresponding src project (still no other cross-references).
- `Directory.Build.props` at the root enabling nullable reference types and
  `TreatWarningsAsErrors=true` for everything under `src/`, and relaxing
  that for `tests/`.
- `.editorconfig` with standard C# conventions (4-space indent, file-scoped
  namespaces, `var` preference for obvious types).
- `.gitignore` covering standard .NET (bin/, obj/, *.user) plus Node
  (node_modules/) plus `.env*` (except `.env.example`) plus
  `appsettings.Development.json`. Do NOT list CLAUDE.md in `.gitignore` —
  instead add it to `.git/info/exclude` (a local, non-versioned exclude
  file), matching this developer's standing convention of keeping
  AI-tooling artifacts out of `.gitignore` itself.
- Root `README.md` — for now, just a one-paragraph placeholder stating the
  project name and that full documentation lands in Phase 20. Do not write
  extensive documentation yet.
- `infrastructure/docker-compose.yml` defining only `postgres` (postgres:16)
  and `redis` (redis:7) services for now, with named volumes and sensible
  default env vars sourced from a `.env.example` file (also create this).
- `.github/workflows/ci.yml` with one job: checkout, setup .NET 9, restore,
  build, `dotnet test`, `dotnet format --verify-no-changes`.
- Empty `docs/` folder with the six placeholder files listed in the plan
  (architecture.md, setup-guide.md, development-guide.md,
  environment-variables.md, deployment-guide.md, troubleshooting.md), each
  containing only a one-line "TODO: Phase 20" placeholder — do not write
  real content yet.

Constraints:
- Do not introduce any NuGet package beyond what's needed for xUnit and the
  ASP.NET Core / Worker Service project templates. No FluentAssertions, no
  AutoMapper, no MediatR — those decisions, if needed, are made explicitly
  in later phases, not assumed now.
- Do not write any domain logic, entities, or controllers yet — this phase
  is structure and tooling only.

After making changes:
1. Run `dotnet build Clarity.sln` and confirm it succeeds.
2. Run `dotnet test Clarity.sln` and confirm it succeeds (0 tests is
   expected and correct).
3. Run `dotnet format --verify-no-changes` and confirm it passes.
4. Run `docker compose -f infrastructure/docker-compose.yml up -d` and
   confirm both containers report healthy via `docker compose ps`, then
   tear them down with `docker compose down`.
5. Fix any errors you encounter from steps 1–4 before proceeding.

Do not implement anything beyond this bootstrap — no Phase 1+ functionality.

When finished, give me:
- A summary of every file created.
- Confirmation that all four validation commands above passed.
- Any decision you had to make that wasn't fully specified here, and why
  you made it that way.
```

---

## 5. Architecture Implementation (Phases 1–3)

### Phase 1 — Domain Layer & Enforced Module Boundaries

**What & why.** `Clarity.Domain` is the dependency-free core: every entity from the Project Spec's Domain Model (§11) as a plain C# record/class with no persistence, web, or AI framework attached. This phase also wires up the **real** project references between all nine `src/` projects according to the Spec's §21.1 dependency table, and adds the architecture test that makes violating that table a build/test failure — establishing the constraint before there's any code that could violate it, which is far cheaper than retrofitting it later.

**Project Spec requirements covered.** `PLAN-ARCHTEST-001` (§21.1 dependency rules); domain foundation for every REQ in the matrix.

**Files / components.**
- `src/Clarity.Domain/Entities/{Player,Account,Match,Participant,Timeline,GameEvent,GameState,DecisionPoint,Decision,Alternative,Insight,Error,Strength,Pattern,RootCause,PreventionRule,TrainingGoal,ChampionProfile,ChampionRecommendation,PlayerProfile,DuoProfile}.cs`
- `src/Clarity.Domain/ValueObjects/{Confidence,EngineVersion,ObservationState,DecisionQuality}.cs`
- `src/Clarity.Domain/Enums/{Role,ErrorTaxonomyCode,DecisionPointType,KnowledgeState,InformationSource,MetricClassification}.cs` — `MetricClassification` directly encodes the Spec's DETERMINISTIC / ESTIMATED / INFERRED / AI-INTERPRETED / UNAVAILABLE taxonomy (§Appendix B) as a first-class enum used across every analytical entity.
- Project references added: `Clarity.Analysis → Clarity.Domain`; `Clarity.AiCoach → Clarity.Domain, Clarity.Contracts`; `Clarity.Ingestion → Clarity.Domain, Clarity.Persistence`; `Clarity.ChampionAdvisor → Clarity.Domain`; `Clarity.Persistence → Clarity.Domain`; `Clarity.Contracts → Clarity.Domain`; `Clarity.Api → everything` (composition root); `Clarity.Worker → Clarity.Ingestion, Clarity.Analysis, Clarity.ChampionAdvisor, Clarity.Persistence`.
- `tests/Clarity.Analysis.Tests/Architecture/DependencyRulesTests.cs` — uses a lightweight reflection-based check (no extra package needed: walk `Assembly.GetReferencedAssemblies()` for each compiled `src/` assembly) asserting the forbidden edges from Spec §21.1 never appear (e.g. `Clarity.Analysis` must never reference `Clarity.Api`, `Clarity.Persistence`, `Clarity.AiCoach`, or any HTTP client assembly).

**Data model.** This phase *is* the data model definition (plain CLR types); no database yet — that's Phase 2.

**Business logic.** None yet — entities are data holders. Business logic enters in Phases 8–13.

**Testing strategy.** Unit tests per entity only where there's non-trivial construction logic (e.g. `Confidence` value object rejecting values outside `[0,1]`). The architecture test is the meaningful test of this phase.

**Acceptance criteria.** All entities from Spec §11 exist and compile; the dependency-rule architecture test exists, passes on the current (near-empty) codebase, and — verified manually once — actually fails if a forbidden reference is temporarily added and then reverted.

**Claude Code Prompt — Phase 1**

```
PHASE 1 — DOMAIN LAYER & ENFORCED MODULE BOUNDARIES

Context: Phase 0 (repository bootstrap) is complete. Before doing anything,
inspect the current repository structure, the existing Clarity.sln, and the
contents of each src/ and tests/ project to confirm Phase 0's output matches
what you expect. Run `dotnet build` and `dotnet test` first to confirm you
are starting from a green baseline; stop and report if not.

Goal: implement the Clarity.Domain layer and wire up the real project
reference graph between all nine src/ projects, enforced by an architecture
test.

Implement, in Clarity.Domain, one file per entity under Entities/, matching
exactly the entity list and relationships in the Master Implementation
Plan §5 Phase 1 and the Project Spec §11 (Domain Model) / §12 (Data Model)
— Player, Account, Match, Participant, Timeline, GameEvent, GameState,
DecisionPoint, Decision, Alternative, Insight, Error, Strength, Pattern,
RootCause, PreventionRule, TrainingGoal, ChampionProfile,
ChampionRecommendation, PlayerProfile, DuoProfile. Use plain C# records
where immutability makes sense (most of these), classes where mutable
state is clearly needed (e.g. entities updated by ingestion). Add
ValueObjects/Confidence.cs (a value object wrapping a decimal in [0,1],
throwing ArgumentOutOfRangeException outside that range), EngineVersion.cs
(a simple semantic-version-like value object), ObservationState.cs, and
DecisionQuality.cs. Add Enums/ for Role, ErrorTaxonomyCode (all codes from
Spec §15.1), DecisionPointType (all types from Spec §14.1),
KnowledgeState (OBSERVED/LAST_KNOWN/INFERRED/UNKNOWN per Spec §13.1),
InformationSource (VISION/EVENT/TEAMMATE/SELF/INFERENCE per Spec §13.2),
and MetricClassification (DETERMINISTIC/ESTIMATED/INFERRED/AI_INTERPRETED/
UNAVAILABLE per Spec Appendix B).

Then update the .csproj files to add these project references, and no
others:
- Clarity.Analysis -> Clarity.Domain
- Clarity.AiCoach -> Clarity.Domain, Clarity.Contracts
- Clarity.Ingestion -> Clarity.Domain, Clarity.Persistence
- Clarity.ChampionAdvisor -> Clarity.Domain
- Clarity.Persistence -> Clarity.Domain
- Clarity.Contracts -> Clarity.Domain
- Clarity.Api -> Clarity.Domain, Clarity.Analysis, Clarity.ChampionAdvisor,
  Clarity.AiCoach, Clarity.Ingestion, Clarity.Persistence, Clarity.Contracts
- Clarity.Worker -> Clarity.Ingestion, Clarity.Analysis,
  Clarity.ChampionAdvisor, Clarity.Persistence, Clarity.Domain

Then, in tests/Clarity.Analysis.Tests/, create an Architecture/ folder with
DependencyRulesTests.cs. Write a test that loads the compiled
Clarity.Analysis assembly (via typeof(SomeTypeInThatAssembly).Assembly) and
asserts, via Assembly.GetReferencedAssemblies(), that it does NOT reference
Clarity.Api, Clarity.Persistence, or Clarity.AiCoach assemblies, and does
not reference any assembly whose name suggests an HTTP client or AI SDK
(document this check clearly with a comment explaining WHY — this enforces
Project Spec §21.1). Write the test so that if I temporarily add a
forbidden reference it fails — verify this yourself by temporarily adding
Clarity.Analysis -> Clarity.Api, confirming the test fails, then reverting
that change and confirming the test passes again. Report both results to
me.

Constraints:
- Only touch files under src/ (for entities, enums, value objects and
  .csproj references) and tests/Clarity.Analysis.Tests/Architecture/.
- Do not implement any business logic, persistence, or API code — that is
  explicitly out of scope for this phase.
- Do not add new NuGet packages for this phase; the architecture test must
  work with reflection over Assembly.GetReferencedAssemblies() alone.

After implementing:
1. Run `dotnet build Clarity.sln` — must succeed.
2. Run `dotnet test Clarity.sln` — must succeed, including the new
   architecture test.
3. Run `dotnet format --verify-no-changes` — must pass.
4. Perform the temporary-forbidden-reference verification described above
   and report the result.
5. Fix any errors before reporting completion.

Do not start Phase 2 (Persistence) work in this session.

When finished, give me:
- A list of every entity/value-object/enum file created, with a one-line
  description of each.
- Confirmation of the four validation steps.
- Any modeling decision you had to make that the Domain Model section of
  the Project Spec left ambiguous, and your reasoning.
```

---

### Phase 2 — Persistence Layer & Initial Migration

**What & why.** Implements `Clarity.Persistence` (EF Core `DbContext`, entity configurations, repository interfaces + implementations) against the schema defined in Project Spec §12, and produces the first EF Core migration. This is the first phase that talks to a real database, so it's also where Testcontainers-based integration testing is introduced as a pattern every later phase reuses.

**Requirements covered.** Data-model foundation for every REQ that persists analytical output (all of Phases 6–13's requirements depend on this schema existing).

**Files / components.** `src/Clarity.Persistence/ClarityDbContext.cs`; `src/Clarity.Persistence/Configurations/*.cs` (one Fluent API configuration class per entity, mapping to the exact tables/columns/indexes from Spec §12 — `matches`, `participants`, `player_knowledge_states`, `decision_points`, `errors`, `patterns`, etc., across the `ingestion`, `analysis`, `profile`, `champion` schemas); `src/Clarity.Persistence/Repositories/{IMatchRepository,MatchRepository, ...}.cs` (interface-per-aggregate, one implementation each); `infrastructure/migrations/` (EF Core migration output, `Initial` migration).

**Data model.** Exactly the schema in Spec §12, including `engine_version` and `confidence` columns on every analytical table, UUIDv7 primary keys (via a small helper `UuidV7.NewUuid()` since .NET 9's `Guid.CreateVersion7()` is used directly — **decision: use the BCL's native `Guid.CreateVersion7()`, no external package needed**), and JSONB columns only for genuinely variable-shape payloads (`raw_match_json`, `raw_timeline_json`, `evidence_json`, `counterfactual_json`, `value_json`).

**Testing strategy.** `Clarity.Api.IntegrationTests` (reused as the general integration-test home for anything needing a real DB) gets a `PostgresFixture` using `Testcontainers.PostgreSql`, spinning up a real Postgres 16 container per test class, applying migrations, and tearing down after. Repository tests verify round-trip persistence and that indexes/constraints from the schema are actually created (query `information_schema`).

**Acceptance criteria.** `dotnet ef database update` against a local/Testcontainers Postgres succeeds from a clean database; every table from Spec §12 exists with the exact columns specified; repository round-trip tests pass.

**Claude Code Prompt — Phase 2**

```
PHASE 2 — PERSISTENCE LAYER & INITIAL MIGRATION

Context: Phase 1 (Domain layer + architecture test) is complete and its
tests pass. Before changing anything, inspect src/Clarity.Domain to see
the exact entity shapes you'll be mapping, and inspect src/Clarity.Persistence
(currently an empty project) and tests/Clarity.Api.IntegrationTests
(currently empty). Run `dotnet build` and `dotnet test` to confirm a green
starting point.

Goal: implement Clarity.Persistence (EF Core DbContext + configurations +
repositories) against the exact schema in the Project Spec, Section 12
(Data Model) — the `ingestion`, `analysis`, `profile`, and `champion`
schemas, covering at minimum: matches, participants, accounts,
player_knowledge_states, decision_points, errors, patterns, and every
other table implied by the Domain entities from Phase 1. Use UUIDv7
primary keys via .NET 9's native Guid.CreateVersion7() — do not add an
external UUID package. Use JSONB columns (via Npgsql's EF Core provider)
only for genuinely variable-shape fields: raw_match_json, raw_timeline_json,
evidence_json, counterfactual_json, value_json — every other column must be
a proper typed relational column, not JSON.

Steps:
1. Add the Npgsql.EntityFrameworkCore.PostgreSQL and
   Microsoft.EntityFrameworkCore.Design packages to Clarity.Persistence.
2. Create ClarityDbContext with a DbSet<T> per aggregate root entity.
3. Create one IEntityTypeConfiguration<T> class per entity under
   Configurations/, setting table name (with correct schema), primary key,
   required columns, indexes (in particular the composite index on
   player_knowledge_states(participant_id, timestamp_ms) and the index on
   matches(game_start_utc) called out in the spec), and foreign keys
   matching the Domain Model relationships from Phase 1.
4. Create a repository interface + implementation per aggregate under
   Repositories/ (IMatchRepository/MatchRepository,
   IParticipantRepository/ParticipantRepository, and so on) — keep these
   thin (CRUD + a few clearly-needed query methods), do not add generic
   repository abstractions or a Unit-of-Work pattern unless you find a
   concrete need for it while implementing.
5. Add the Testcontainers.PostgreSql NuGet package to
   tests/Clarity.Api.IntegrationTests and create a PostgresFixture
   (implementing IAsyncLifetime) that starts a postgres:16 container,
   applies EF Core migrations, and exposes a working DbContext to tests.
6. Generate the initial EF Core migration (`dotnet ef migrations add
   Initial --project src/Clarity.Persistence --startup-project
   src/Clarity.Api`) and place the output where EF Core expects it;
   also copy/reference it so infrastructure/migrations/ reflects the
   current migration state per the repository layout in the plan.
7. Write integration tests (using the PostgresFixture) for at least the
   Match and Participant repositories: create, retrieve, and verify the
   expected columns/indexes exist by querying information_schema or by
   asserting EF Core's model matches expectations.

Constraints:
- Only touch src/Clarity.Persistence, tests/Clarity.Api.IntegrationTests,
  and migration output locations. Do not touch Clarity.Domain except if you
  find a genuine defect from Phase 1 that blocks mapping — if so, fix only
  that specific issue and clearly call it out in your summary, do not do a
  broader refactor.
- Do not implement any ingestion, analysis, or API logic yet.
- Do not add a generic repository/unit-of-work framework package (e.g. no
  MediatR, no third-party repository library) — keep it hand-rolled and
  simple, consistent with a solo-developer modular monolith.

After implementing:
1. Run `dotnet build Clarity.sln` — must succeed.
2. Run `dotnet test Clarity.sln` — must succeed, including the new
   Testcontainers-based integration tests (Docker must be available; if it
   is not, tell me clearly rather than silently skipping).
3. Confirm the migration applies cleanly to a fresh database.
4. Run `dotnet format --verify-no-changes` — must pass.
5. Fix any errors before reporting completion.

Do not start Phase 3 (infra/CI baseline) or any ingestion work in this
session.

When finished, give me:
- The full list of tables created and which entity/configuration file
  produced each.
- Confirmation of all validation steps, including whether Testcontainers
  ran successfully in this environment.
- Any schema decision you had to make that Section 12 of the Project Spec
  left ambiguous, and your reasoning.
```

---

### Phase 3 — Infrastructure & CI Baseline Hardening

**What & why.** Expands the Phase 0 CI skeleton and Docker Compose file into something that actually reflects a real (if still mostly empty) application: adds the `Clarity.Api` and `Clarity.Worker` services to Docker Compose (even though they have almost no functionality yet, this validates the container build path early rather than discovering Dockerfile problems in Phase 19), introduces environment-variable-based configuration (including the placeholder for the Riot API key secret, satisfying the *structural* half of REQ-SEC-001 even though ingestion code doesn't exist yet), and upgrades CI to run the Testcontainers-based integration tests from Phase 2 (which requires Docker-in-Docker or an equivalent CI runner capability).

**Requirements covered.** Structural half of `REQ-SEC-001`; foundation for `PLAN-CI-001` and `PLAN-OBS-001` (health check stubs added now, fleshed out in Phase 19).

**Files / components.** `src/Clarity.Api/Dockerfile`, `src/Clarity.Worker/Dockerfile`, updated `infrastructure/docker-compose.yml` (postgres, redis, api, worker services, with the api/worker reading `RIOT_API_KEY` and `ConnectionStrings__Default` from environment), `.env.example` updated, `src/Clarity.Api/Program.cs` gets a minimal `/health` endpoint (liveness only — readiness comes in Phase 19 once there's something meaningful to check), `.github/workflows/ci.yml` updated to run integration tests with Docker available.

**Testing strategy.** The CI pipeline itself is the test for this phase — a green run on GitHub Actions that includes the Testcontainers-based Phase 2 tests is the acceptance bar. `docker compose up` locally must bring up all four services without crash-looping.

**Acceptance criteria.** `docker compose up` starts postgres, redis, api, and worker cleanly; `curl localhost:PORT/health` returns 200; CI runs the full test suite including integration tests and passes.

**Claude Code Prompt — Phase 3**

```
PHASE 3 — INFRASTRUCTURE & CI BASELINE HARDENING

Context: Phases 0–2 are complete (repository bootstrap, domain layer with
architecture test, persistence layer with an initial migration and
Testcontainers-based integration tests, all passing). Before making
changes, inspect the current infrastructure/docker-compose.yml,
.github/workflows/ci.yml, and the Program.cs files of Clarity.Api and
Clarity.Worker to see their current (near-empty) state. Run
`dotnet build` and `dotnet test` to confirm the green baseline.

Goal: make the application containers real (even though they do almost
nothing functionally yet), wire environment-based configuration including
a placeholder for the Riot API key secret, add a minimal health endpoint,
and upgrade CI so it runs the Testcontainers-based integration tests from
Phase 2.

Steps:
1. Create a Dockerfile for Clarity.Api (multi-stage: SDK build stage, ASP.NET
   runtime final stage) and one for Clarity.Worker (SDK build stage, .NET
   runtime final stage — no ASP.NET needed for a worker).
2. Update infrastructure/docker-compose.yml to add `api` and `worker`
   services built from those Dockerfiles, depending on `postgres` and
   `redis` being healthy first (use depends_on with condition:
   service_healthy and add healthchecks to postgres/redis if not already
   present). Both services should read configuration from environment
   variables: ConnectionStrings__Default (Postgres connection string),
   Redis__ConnectionString, and RIOT_API_KEY (a placeholder value for now
   — ingestion code that actually uses it doesn't exist until Phase 6).
   Update .env.example accordingly with placeholder values and comments.
3. In Clarity.Api's Program.cs, add a minimal `/health` endpoint that
   returns 200 with a simple JSON body (status, timestamp) — this is a
   liveness check only; a real readiness check that verifies DB
   connectivity is added later once there's a meaningful dependency graph.
   Do not over-build this now.
4. Update .github/workflows/ci.yml so the existing job (or a new job, your
   call, but keep the pipeline as one coherent workflow file) has Docker
   available to run the Testcontainers-based tests from Phase 2 — GitHub
   Actions' ubuntu-latest runners have Docker available by default, so this
   is mostly about confirming `dotnet test` in CI actually exercises those
   tests and doesn't skip them silently. Add a step that explicitly builds
   the Clarity.Api and Clarity.Worker Docker images (`docker build`) as a
   validation step, but do not push them anywhere yet — no registry/deploy
   step in this phase.

Constraints:
- Do not implement any ingestion, ANALYSIS, or business-logic code.
- Do not add a reverse proxy, TLS termination, or production orchestration
  (Kubernetes, etc.) — Docker Compose only, per the Project Spec's
  architecture decision.
- Keep the health endpoint minimal — no dependency checks yet.

After implementing:
1. Run `docker compose -f infrastructure/docker-compose.yml up -d --build`
   and confirm all four services (postgres, redis, api, worker) start and
   stay up (no crash loops) — check with `docker compose ps`.
2. `curl` the api service's `/health` endpoint and confirm a 200 response.
3. Run `docker compose down`.
4. Run `dotnet build`, `dotnet test`, and `dotnet format --verify-no-changes`
   locally and confirm all pass.
5. If you have a way to validate the GitHub Actions workflow syntax
   locally (e.g. `actionlint` if available), do so; otherwise note that it
   needs to be validated on first push.
6. Fix any errors before reporting completion.

Do not begin any Phase 4+ (ingestion) work in this session.

When finished, give me:
- A summary of every file created/modified.
- Confirmation of every validation step above, including the docker compose
  and health-check checks.
- Any configuration or infrastructure decision you had to make that wasn't
  fully specified, and your reasoning.
```

---

## 6. Feature-by-Feature Implementation (Phases 4–17)

### Feature 1 — Riot API Client & Typed Models (Phase 4)

#### Objective
Provide a strongly-typed, testable C# wrapper around the Riot Games endpoints identified as `FEASIBLE` in Project Spec §8.1 (Account-V1, Summoner-V4, League-V4, Match-V5, Match-V5 Timeline), with zero rate-limiting or persistence concerns yet — those are added in Phase 6. This isolates "how do we talk to Riot" from "how do we ingest at scale," so each can be tested independently.

#### Requirements
Foundational for `REQ-DATA-001`, `REQ-DATA-002`, `REQ-DATA-003`.

#### Dependencies
Phase 1 (Domain — for shared value objects), Phase 3 (config/secrets plumbing for the API key placeholder).

#### Implementation Steps
1. Add `Clarity.Ingestion/RiotApi/RiotApiClient.cs` using `HttpClient` via `IHttpClientFactory` (named client `"RiotApi"`), configured with base address per-region (region routing per Spec §8: `europe`/`americas`/`asia` for Match-V5/Account-V1, platform routing e.g. `euw1` for Summoner-V4/League-V4).
2. Define typed response models under `RiotApi/Models/` matching Riot's actual JSON shapes exactly for: `AccountDto`, `SummonerDto`, `LeagueEntryDto`, `MatchDto` (full nested structure: metadata, info, participants, teams, challenges), `MatchTimelineDto` (metadata, info, frames, events — model the event union type as a discriminated set of event DTOs keyed by `type`).
3. Define `IRiotApiClient` interface with methods: `GetAccountByRiotIdAsync`, `GetSummonerByPuuidAsync`, `GetLeagueEntriesByPuuidAsync`, `GetMatchIdsByPuuidAsync`, `GetMatchAsync`, `GetMatchTimelineAsync` — each returning a `Result<T>`-style wrapper (not throwing on 404/429; those are meaningful outcomes the caller must handle, especially once Phase 6 adds retry logic).
4. Record fixture JSON responses (anonymized/synthetic but structurally accurate) for at least: one full match, one full timeline, one account lookup, one 429 response, one 404 response — store under `tests/Clarity.Ingestion.Tests/Fixtures/` (create this test project now if not already present from Phase 0's list — note: add it as a new test project, this is a legitimate scope addition since Phase 0 only listed the five test projects known at that time; call this out explicitly).
5. Write contract tests using a fake `HttpMessageHandler` that serves the fixture files, so ingestion tests never hit Riot's live API or its rate limits.

#### Files / Components
`src/Clarity.Ingestion/RiotApi/RiotApiClient.cs`, `IRiotApiClient.cs`, `Models/*.cs`; `tests/Clarity.Ingestion.Tests/RiotApiClientTests.cs`, `Fixtures/*.json`.

#### Data Model
None persisted yet (Phase 6 persists raw payloads). DTOs are transient.

#### API / Interfaces
`IRiotApiClient` is the only interface the rest of the ingestion module depends on — this is the seam that makes Phase 6's contract tests possible.

#### Business Logic
None — this is a pure data-access wrapper. No interpretation of match data happens here.

#### Edge Cases
- 429 response → return a typed `RateLimitedResult` (not an exception) so callers can decide policy.
- 404 (unknown match/summoner) → typed `NotFoundResult`.
- Malformed/unexpected JSON shape → log and surface a typed `ParseErrorResult` rather than an unhandled `JsonException` bubbling up mid-ingestion.
- Timeline events with a `type` value not in the modeled set (Riot adds new event types over time) → deserialize into a generic `UnknownGameEvent` DTO rather than failing the whole timeline parse.

#### Security Considerations
The API key is read from configuration (`RIOT_API_KEY` env var, per Phase 3) and attached via a `DelegatingHandler`, never logged, never included in exception messages (scrub it if it ever ends up in a request URL debug log).

#### Testing Strategy
- Unit: DTO deserialization against fixture JSON for match, timeline, account, summoner, league-entry.
- Contract: full `IRiotApiClient` method calls against the fake handler for success, 429, 404, and malformed-JSON fixtures.
- No integration tests against live Riot API (never, at any phase — contract tests against recorded fixtures are the permanent strategy per Project Spec §25).

#### Acceptance Criteria
- [ ] All six client methods implemented and covered by contract tests for success, 429, and 404 paths.
- [ ] Match and Timeline DTOs deserialize a full real-shaped fixture without data loss (spot-check every top-level field).
- [ ] API key never appears in logs (grep test output for the placeholder key value used in test config).

#### Claude Code Prompt — Feature 1 / Phase 4
```
PHASE 4 — RIOT API CLIENT & TYPED MODELS

Context: Phases 0–3 are complete (bootstrap, domain, persistence,
infra/CI). Inspect src/Clarity.Ingestion (currently empty except for its
.csproj) and the current test project layout before making changes. Run
`dotnet build` and `dotnet test` to confirm a green baseline.

Goal: implement a typed, testable Riot API client covering exactly the
endpoints marked FEASIBLE in the Project Spec, Section 8.1: Account-V1
(by-riot-id), Summoner-V4 (by-puuid), League-V4 (entries by-puuid),
Match-V5 (match ids by-puuid, match by id, match timeline by id). Do not
implement rate limiting, retries, or persistence in this phase — those
belong to Phase 6. This phase is purely "can we correctly call Riot and
deserialize the response."

Steps:
1. Add an IRiotApiClient interface and RiotApiClient implementation under
   src/Clarity.Ingestion/RiotApi/, using IHttpClientFactory with a named
   client "RiotApi". Model Riot's regional routing correctly: Account-V1
   and Match-V5 use the continental routing values (europe/americas/asia),
   Summoner-V4 and League-V4 use platform routing values (e.g. euw1) — make
   both configurable, not hardcoded to one region.
2. Under RiotApi/Models/, create DTOs matching Riot's actual response
   shapes: AccountDto, SummonerDto, LeagueEntryDto, MatchDto (with nested
   Metadata, Info, Participant, Team, Challenges objects matching the real
   Match-V5 schema), MatchTimelineDto (Metadata, Info, Frames, Events).
   Model the timeline event stream as a base GameEventDto with a
   discriminator on the "type" field, with derived types for at least:
   champion kill, ward placed, ward killed, elite monster kill, building
   kill, item purchased, skill level up, level up. Any event type you
   encounter in real Riot documentation that doesn't fit a specific derived
   type should still deserialize successfully into a generic
   UnknownGameEventDto rather than throwing.
3. Every IRiotApiClient method must return a result type that distinguishes
   success, rate-limited (429), not-found (404), and parse-error outcomes
   WITHOUT throwing exceptions for these expected cases — only throw for
   genuinely unexpected failures (e.g. network unreachable). Design this
   result type yourself (a simple discriminated union / result wrapper is
   fine, don't add a third-party Result-type library).
4. Create a new test project tests/Clarity.Ingestion.Tests (this wasn't in
   the original Phase 0 list — that's expected and fine, call it out in
   your summary) referencing Clarity.Ingestion, xUnit, and Microsoft's
   testing packages already used elsewhere in the solution for consistency.
5. Under Fixtures/, create realistic (synthetic but structurally accurate —
   do not fabricate implausible field values) JSON fixture files for: a
   full match response, a full timeline response, an account lookup
   response, a 429 error response, and a 404 error response.
6. Implement RiotApiClientTests.cs using a fake HttpMessageHandler that
   serves these fixtures based on the request URL, so tests never make a
   real network call. Cover: successful deserialization of match and
   timeline fixtures (assert specific field values round-trip correctly),
   the 429 path returns your rate-limited result type, the 404 path
   returns your not-found result type, and a deliberately malformed JSON
   fixture returns your parse-error result type without throwing.

Constraints:
- Only touch src/Clarity.Ingestion and the new tests/Clarity.Ingestion.Tests
  project (plus adding that new project to Clarity.sln).
- Do not implement rate limiting, retry/backoff, database persistence, or
  the account-linking/match-ingestion business logic — those are Phases 5
  and 6.
- Use only System.Net.Http.Json / System.Text.Json for
  serialization — do not add Newtonsoft.Json or a REST client library
  (e.g. no Refit, no RestSharp) unless you find a concrete blocker with the
  BCL approach, in which case stop and tell me before adding a dependency.

After implementing:
1. Run `dotnet build Clarity.sln` — must succeed, including the new test
   project now referenced in the .sln.
2. Run `dotnet test Clarity.sln` — must succeed, all Phase 4 contract
   tests passing.
3. Run `dotnet format --verify-no-changes` — must pass.
4. Grep the test output and any log output for the literal placeholder API
   key value used in test configuration — confirm it never appears in
   logs.
5. Fix any errors before reporting completion.

Do not begin Phase 5 (account linking) or Phase 6 (rate limiting/ingestion
job) work in this session.

When finished, give me:
- The full list of files created.
- Confirmation of every validation step.
- Any Riot API schema detail you were uncertain about and how you resolved
  it (e.g. exact field names in Challenges — note if you based this on
  your training knowledge vs. something you'd want me to verify against
  Riot's live docs before Phase 5).
```

---

### Feature 2 — Account Linking (Phase 5)

#### Objective
Implement `REQ-DATA-001`: resolve a Riot ID (`gameName#tagLine`) to a PUUID and persist a verified link between that Riot account and a Clarity `Player`.

#### Requirements
`REQ-DATA-001` in full — acceptance criteria per Project Spec: given a Riot ID and region, the system resolves and stores the PUUID, summoner metadata, and current ranked tier, associated with the authenticated Clarity player.

#### Dependencies
Phase 2 (Persistence — `Account`/`Player` tables), Phase 4 (Riot API client).

#### Implementation Steps
1. `Clarity.Ingestion/AccountLinking/AccountLinkingService.cs`: `LinkAccountAsync(playerId, gameName, tagLine, region)` — calls `IRiotApiClient.GetAccountByRiotIdAsync`, then `GetSummonerByPuuidAsync`, then `GetLeagueEntriesByPuuidAsync`, and persists an `Account` entity via `IAccountRepository`.
2. Idempotency: linking an already-linked Riot ID to the same player updates the existing `Account` row rather than duplicating it; linking a Riot ID already owned by a *different* Clarity player is rejected with a clear domain error (ownership is exclusive).
3. Minimal API endpoint stub in `Clarity.Api` (`POST /api/v1/accounts/link`) — full API surface is Phase 14, but this one endpoint is needed now to make the feature testable end-to-end and is reused as-is later.

#### Files / Components
`src/Clarity.Ingestion/AccountLinking/{AccountLinkingService,IAccountLinkingService}.cs`; `src/Clarity.Persistence/Repositories/{IAccountRepository,AccountRepository}.cs`; `src/Clarity.Api/Controllers/AccountsController.cs`; `src/Clarity.Contracts/Accounts/{LinkAccountRequest,LinkAccountResponse}.cs`.

#### Data Model
`accounts` table (per Spec §12 `ingestion` schema, extended with `player_id`, `riot_game_name`, `riot_tag_line`, `region`, `linked_at`).

#### API / Interfaces
`POST /api/v1/accounts/link` — request `{ gameName, tagLine, region }`, response `{ accountId, puuid, summonerLevel, currentRank }`.

#### Business Logic
- One Riot account can be linked to exactly one Clarity player at a time (exclusivity rule above).
- Region must be one of the platform routing values Clarity supports at MVP (start with `euw1` only, per the developer's own region, per memory context — but implement the region parameter generically so adding more later is a config change, not a code change).

#### Edge Cases
- Riot ID doesn't exist (404 from Account-V1) → clear `AccountNotFoundException` surfaced as a 404 with a helpful message, not a generic 500.
- Riot API rate-limited at link time → return 503 with a `Retry-After` hint, do not silently fail.
- Re-linking the same account (already linked to the same player) → succeeds idempotently, refreshes cached summoner/rank data.

#### Security Considerations
The endpoint requires authentication (JWT) even though full auth hardening is Phase 18 — implement a minimal placeholder auth check now (e.g. a required `X-Player-Id` header validated against a stub) and explicitly flag in code comments and in the final summary that this is replaced by real JWT auth in Phase 18, not production-ready as-is.

#### Testing Strategy
- Unit: `AccountLinkingService` against a mocked `IRiotApiClient` (success, not-found, rate-limited paths) and mocked `IAccountRepository` (new link, idempotent re-link, ownership-conflict rejection).
- Integration: `POST /api/v1/accounts/link` against Testcontainers Postgres + the fake Riot HTTP handler from Phase 4.

#### Acceptance Criteria
- [ ] Linking a new account creates exactly one `Account` row with correct PUUID/summoner/rank data.
- [ ] Re-linking the same Riot ID to the same player is idempotent (no duplicate row).
- [ ] Linking a Riot ID already owned by a different player is rejected.
- [ ] All Riot API failure modes (404, 429) surface as sensible HTTP responses, not 500s.

#### Claude Code Prompt — Feature 2 / Phase 5
```
PHASE 5 — ACCOUNT LINKING (REQ-DATA-001)

Context: Phases 0–4 are complete. Inspect src/Clarity.Ingestion/RiotApi
(the client from Phase 4), src/Clarity.Persistence (schema from Phase 2),
and src/Clarity.Api (currently near-empty besides the health endpoint from
Phase 3) before making changes. Run `dotnet build` and `dotnet test` to
confirm a green baseline.

Goal: implement REQ-DATA-001 exactly as specified in the Project Spec —
Riot ID to PUUID resolution and account linking, persisted and idempotent.

Steps:
1. In src/Clarity.Persistence, add an `accounts` entity configuration (if
   not already fully specified in Phase 2 — check first) with columns:
   id, player_id, puuid, riot_game_name, riot_tag_line, region,
   summoner_level, current_rank (nullable, store tier/division/lp as a
   small owned type or separate columns, your call — keep it simple), and
   linked_at. Add a unique constraint on (puuid) — a given Riot account can
   only ever map to one row, enforcing single ownership at the database
   level, not just in application code.
2. Add IAccountRepository / AccountRepository with methods: GetByPuuid,
   GetByPlayerAndRegion, Add, Update.
3. In src/Clarity.Ingestion/AccountLinking/, implement
   IAccountLinkingService / AccountLinkingService with a method
   LinkAccountAsync(playerId, gameName, tagLine, region) that: calls
   IRiotApiClient.GetAccountByRiotIdAsync, then GetSummonerByPuuidAsync,
   then GetLeagueEntriesByPuuidAsync; if the PUUID is already linked to a
   DIFFERENT player, throw a clear domain exception (define
   AccountAlreadyLinkedException); if already linked to the SAME player,
   update the existing row's cached summoner/rank data instead of
   inserting a duplicate; otherwise insert a new Account row.
4. In src/Clarity.Api/Controllers/, add AccountsController with a POST
   /api/v1/accounts/link endpoint accepting { gameName, tagLine, region }
   and returning { accountId, puuid, summonerLevel, currentRank }. Add a
   MINIMAL placeholder authentication check reading a required
   X-Player-Id header — add a clear code comment AND mention explicitly in
   your final summary that this is a placeholder replaced by real JWT auth
   in Phase 18, and is not production-safe as-is.
5. Map Riot API failure outcomes to sensible HTTP responses: account not
   found -> 404 with a clear message; Riot API rate-limited -> 503 with a
   Retry-After header if Riot provided one; account-already-linked-to-
   another-player -> 409 Conflict.

Testing:
- Unit tests for AccountLinkingService covering: new link success,
  idempotent re-link to same player, rejection when linking to a different
  player, not-found propagation, rate-limited propagation — mock
  IRiotApiClient and IAccountRepository, do not hit a real database or the
  fake HTTP handler here (that's for the integration test).
- Integration test (using the Testcontainers Postgres fixture from Phase 2
  and the fake Riot HTTP handler pattern from Phase 4) exercising the full
  POST /api/v1/accounts/link endpoint end to end for the success and
  conflict cases.

Constraints:
- Only touch src/Clarity.Persistence (accounts config/repository),
  src/Clarity.Ingestion/AccountLinking, src/Clarity.Api/Controllers
  (AccountsController), src/Clarity.Contracts (request/response DTOs), and
  their corresponding test files.
- Do not implement match ingestion, rate limiting beyond what Phase 4
  already returns as typed results, or real JWT authentication — those are
  explicitly out of scope (Phases 6 and 18 respectively).
- If this requires a new EF Core migration, generate it following the same
  process as Phase 2.

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` —
   all must pass.
2. Confirm the new migration (if any) applies cleanly.
3. Manually walk through the four acceptance criteria in your summary and
   confirm each is met by a specific test.
4. Fix any errors before reporting completion.

Do not begin Phase 6 (rate limiter + match ingestion job) work in this
session.

When finished, give me:
- Summary of files created/modified.
- Confirmation of all validation steps.
- Explicit confirmation that the placeholder auth check is clearly flagged
  as temporary.
- Any open question about region support scope (the plan suggests starting
  with euw1 only, generically parameterized) that you'd want confirmed.
```

---

### Feature 3 — Rate Limiter & Match/Timeline Ingestion (Phase 6)

#### Objective
Implement `REQ-DATA-002` and `REQ-DATA-003`: given a linked account, ingest its last N ranked matches and timelines, respecting Riot's dual (app + method) rate limits, persisting raw payloads immutably before any interpretation.

#### Requirements
`REQ-DATA-002`, `REQ-DATA-003` in full.

#### Dependencies
Phase 4 (Riot API client), Phase 5 (linked accounts to ingest for), Phase 2 (persistence for raw payload storage), Phase 3 (Worker container).

#### Implementation Steps
1. `Clarity.Ingestion/RateLimiting/TokenBucketLimiter.cs` — two independent buckets per Riot API key: an app-rate bucket and a per-method bucket (Match-V5 and Timeline calls share a method bucket distinct from Account/Summoner/League), refilled on a timer, `WaitForSlotAsync()` blocks/queues rather than rejecting outright, with a hard ceiling to avoid unbounded queue growth under heavy backlog.
2. `Clarity.Ingestion/MatchIngestion/MatchIngestionJob.cs` — for a given account: fetch match ID list (respecting a configurable `count`, default 20 per Spec §8.4 cost model), diff against already-ingested `riot_match_id`s (idempotent — never re-ingest), enqueue one persistence-and-analysis-trigger unit of work per new match ID.
3. Raw payload persistence: `matches.raw_match_json` / `raw_timeline_json` written exactly as received, **never mutated** after insert (enforce this at the repository level — no `Update` method exists for these columns, only `Insert`).
4. Wire `Clarity.Worker`'s job host (Hangfire on Postgres per Spec Technology Decisions table) to run `MatchIngestionJob` on a recurring schedule per linked account, plus an on-demand trigger callable from the API (used by the `POST /api/v1/accounts/{id}/ingest` endpoint stub, full API surface still Phase 14).
5. 429 handling: on a 429 response mid-batch, the limiter's bucket state is corrected from Riot's own rate-limit headers if present, the specific failed request is re-queued with backoff, and the batch continues rather than aborting entirely.

#### Files / Components
`src/Clarity.Ingestion/RateLimiting/{TokenBucketLimiter,ITokenBucketLimiter}.cs`; `src/Clarity.Ingestion/MatchIngestion/{MatchIngestionJob,IMatchIngestionJob}.cs`; `src/Clarity.Worker/Jobs/RecurringIngestionScheduler.cs`; `src/Clarity.Persistence/Repositories/{IMatchRepository,MatchRepository}.cs` (insert-only raw payload methods); Hangfire package added to `Clarity.Worker` and `Clarity.Persistence` (Postgres storage provider).

#### Data Model
`matches` table exactly per Spec §12 (`raw_match_json`, `raw_timeline_json` as JSONB, `ingested_at`), plus a Hangfire-managed job-state schema (auto-created by the Hangfire Postgres provider — document this in `docs/architecture.md` during Phase 20 as an accepted extra schema, not a spec deviation).

#### API / Interfaces
Internal: `IMatchIngestionJob.IngestRecentMatchesAsync(accountId, count)`. External (stub now, hardened Phase 14/18): `POST /api/v1/accounts/{id}/ingest`.

#### Business Logic
- Never re-fetch or re-store a match already present by `riot_match_id` (idempotency is load-bearing for cost control, per Spec §8.4).
- Ingestion jobs are safely retryable — a crash mid-batch must not leave partial/corrupt state; each match's insert is a single transaction (match + timeline together, or neither).
- Only ranked queue IDs are ingested by default (configurable), matching the Spec's "ranked matches" framing throughout.

#### Edge Cases
- Riot returns a match ID whose full match payload subsequently 404s (rare but possible, e.g. remade/cancelled games) → log and skip, don't fail the whole batch.
- Duplicate concurrent ingestion triggers for the same account (user double-clicks "sync") → the unique constraint on `riot_match_id` makes the second insert a no-op, not an error, when guarded by an upsert/"insert if not exists" pattern.
- Account with zero ranked matches in the requested window → succeeds with zero matches ingested, not an error.
- Sustained 429s (key genuinely exhausted) → job backs off exponentially and eventually reports a "rate limited, will retry" status rather than looping tightly.

#### Security Considerations
Raw match/timeline JSON from Riot contains other players' PUUIDs and names (public data, per Spec §23 Privacy) — stored as-is per the Spec's privacy stance (no persistent non-consenting-player profiles are *built*, but the raw payload legitimately contains their data transiently as part of the requesting player's own match).

#### Testing Strategy
- Unit: `TokenBucketLimiter` math (refill timing, dual-bucket interaction, queuing behavior under simulated load) — no real time delays, use a fake/controllable clock.
- Contract: `MatchIngestionJob` against the Phase 4 fake HTTP handler, including a fixture that returns 429 mid-batch, verifying the batch completes after backoff.
- Integration: full ingestion run against Testcontainers Postgres, asserting exact row counts, idempotency on re-run, and transactional integrity on a simulated mid-batch crash.

#### Acceptance Criteria
- [ ] Ingesting 20 matches for a fresh account costs the expected ≈42 request budget (Spec §8.4) and completes without exceeding the configured rate limit.
- [ ] Re-running ingestion for the same account ingests zero duplicate matches.
- [ ] A simulated 429 mid-batch does not abort the batch; ingestion completes after backoff.
- [ ] Raw payloads are never mutated after insert (verified by a test attempting an update path doesn't exist / is rejected).

#### Claude Code Prompt — Feature 3 / Phase 6
```
PHASE 6 — RATE LIMITER & MATCH/TIMELINE INGESTION (REQ-DATA-002, REQ-DATA-003)

Context: Phases 0–5 are complete (bootstrap through account linking).
Inspect src/Clarity.Ingestion/RiotApi (Phase 4 client), the accounts
persistence from Phase 5, and src/Clarity.Worker (currently just a
skeleton with the Dockerfile from Phase 3) before making changes. Run
`dotnet build` and `dotnet test` to confirm a green baseline.

Goal: implement REQ-DATA-002 (ingest last N ranked matches + timelines) and
REQ-DATA-003 (rate-limit-aware ingestion queue with backoff) exactly as
specified in Project Spec Section 8.

Steps:
1. In src/Clarity.Ingestion/RateLimiting/, implement ITokenBucketLimiter /
   TokenBucketLimiter maintaining two independent token buckets: an
   application-wide rate bucket and a method-scoped bucket for Match-V5 /
   Timeline calls specifically (Account-V1/Summoner-V4/League-V4 calls, used
   in Phase 5, share a separate lighter-weight bucket — if Phase 5 didn't
   already rate-limit those calls, that's fine, this phase is the first
   to enforce limits properly across the board). Make the limiter accept
   an injectable clock abstraction (not DateTime.UtcNow directly) so tests
   can simulate time passing without real delays. WaitForSlotAsync should
   asynchronously wait (not busy-poll) until a slot is available, with a
   configurable maximum queue depth after which it fails fast rather than
   growing unboundedly.
2. Add the Hangfire.Core, Hangfire.PostgreSql, and Hangfire.AspNetCore (for
   the dashboard, optional but useful for a solo developer debugging
   ingestion) NuGet packages to Clarity.Worker (and Clarity.Persistence if
   needed for the storage provider setup). Configure Hangfire to use the
   same Postgres database, in its own schema (Hangfire manages this
   automatically).
3. In src/Clarity.Ingestion/MatchIngestion/, implement IMatchIngestionJob /
   MatchIngestionJob with IngestRecentMatchesAsync(accountId, count =
   20): fetches the match ID list via IRiotApiClient (through the rate
   limiter), diffs against already-persisted riot_match_id values for that
   account (query first, do not attempt-then-catch-conflict as the primary
   strategy), and for each new match ID fetches the match + timeline
   (through the rate limiter) and persists both in a single transaction.
   On a 429 for an individual request mid-batch, back off (read
   Retry-After if Riot provides it, otherwise use a sane default) and
   retry that specific request — do not abort the whole batch.
4. Update src/Clarity.Persistence's match repository so raw payload columns
   (raw_match_json, raw_timeline_json) are only ever set at insert time —
   do not expose any repository method that would update an existing
   match's raw JSON. Enforce idempotency via a "does this riot_match_id
   already exist" check before insert.
5. In src/Clarity.Worker, add a recurring job registration
   (RecurringIngestionScheduler) that, for every linked account, triggers
   IngestRecentMatchesAsync on a schedule (make the interval configurable,
   default hourly — do not hardcode a value that would be wasteful of the
   rate-limited API budget). Also expose a method that can be triggered
   on-demand (this will be wired to an API endpoint in Phase 14, but write
   the Worker-side entry point now so it exists to be called).

Testing:
- Unit test TokenBucketLimiter using the injectable fake clock: verify
  refill timing, dual-bucket interaction (a method-bucket exhaustion
  blocks even when the app bucket has room, and vice versa), and queuing
  behavior when many requests arrive faster than the refill rate.
- Contract test MatchIngestionJob against the Phase 4 fake HTTP handler
  pattern, adding a new fixture scenario where the handler returns 429 for
  the first attempt at a specific match and 200 on retry — assert the job
  completes successfully and that specific match is still ingested.
- Integration test (Testcontainers Postgres) running a full ingestion for
  a seeded linked account against fixture data: assert exact row counts,
  re-run the same ingestion and assert zero new rows are created
  (idempotency), and simulate a crash after partial batch completion
  (e.g. by cancelling the operation mid-way in a test) to confirm no
  partially-written match row exists afterward.

Constraints:
- Only touch src/Clarity.Ingestion (RateLimiting/, MatchIngestion/),
  src/Clarity.Worker, src/Clarity.Persistence (match repository changes
  only), and their test projects.
- Do not implement the API endpoint for on-demand ingestion trigger yet
  (Phase 14) — just the Worker-side method it will call.
- Do not implement Game State Reconstruction or any analysis logic (Phase
  7+) — this phase stops at "raw match and timeline JSON is correctly and
  idempotently persisted."
- Do not add a message-queue technology (Kafka, RabbitMQ) — the Project
  Spec explicitly chose Hangfire-on-Postgres for this scale; do not
  second-guess that decision.

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` —
   all must pass.
2. Manually trace through the acceptance criteria in the Master
   Implementation Plan's Feature 3 section and confirm each is backed by a
   specific passing test.
3. Start the full docker-compose stack and confirm the Hangfire dashboard
   (if you wired one) or at least the worker logs show the recurring job
   registered.
4. Fix any errors before reporting completion.

Do not begin Phase 7 (Game State Reconstruction) work in this session.

When finished, give me:
- Summary of files created/modified.
- Confirmation of all validation steps.
- The actual request-count math you observed for a 20-match test
  ingestion, compared against the ≈42-request estimate in Spec §8.4.
- Any open question about rate-limit tuning (bucket sizes, refill rates)
  you'd want confirmed against real Riot API documentation before this
  goes anywhere near production traffic.
```

---

### Feature 4 — Game State Reconstruction (Phase 7)

#### Objective
Transform a match's raw, persisted Timeline JSON into a chronological, strongly-typed, queryable in-memory/queryable-store representation — gold/XP/position/objective snapshots per minute and a normalized discrete event stream — that every downstream analysis engine consumes instead of re-parsing raw JSON.

#### Requirements
Foundational for `REQ-KNOWLEDGE-001`, `REQ-KNOWLEDGE-002`, and every Decision/Error/Pattern requirement; not itself a numbered `REQ` in the Spec but explicitly called out as pipeline step 3 in Spec §10.3.

#### Dependencies
Phase 6 (raw Timeline JSON must be persisted first). This module lives in `Clarity.Analysis` and must **not** depend on `Clarity.Ingestion` or any HTTP client (per the Spec §21.1 dependency rule) — it takes already-persisted raw JSON as input, read via `Clarity.Persistence` repositories, not via a live Riot call.

#### Implementation Steps
1. `Clarity.Analysis/GameState/GameStateReconstructor.cs`: pure function `Reconstruct(rawTimelineJson, rawMatchJson) -> ReconstructedTimeline` — deserializes the raw JSON (using the same DTO shapes from Phase 4's `Clarity.Ingestion.RiotApi.Models`, referenced read-only, or a parallel internal model if keeping `Clarity.Analysis` fully decoupled from `Clarity.Ingestion` — **decision: define Analysis-internal DTOs in `Clarity.Analysis/GameState/Models/` and map from the Ingestion DTOs at the Worker's orchestration layer**, so `Clarity.Analysis` truly has zero dependency on `Clarity.Ingestion`, satisfying the architecture test from Phase 1 unambiguously).
2. Normalize the per-minute participant frames into a `ParticipantFrameSeries` (gold, XP, CS, level, position per participant per timestamp).
3. Normalize the discrete event stream into a strongly-typed, chronologically-sorted `List<NormalizedGameEvent>` — a closed set of Clarity-internal event types (kill, ward-placed, ward-killed, building-destroyed, monster-killed, item-purchased, skill-level-up, level-up), with `UnknownGameEvent`s from Phase 4 preserved but explicitly flagged as not analyzable.
4. Persist the reconstructed timeline in `Clarity.Persistence` as its own versioned artifact (`analysis.reconstructed_timelines`, keyed by `match_id` + `engine_version`) so downstream engines never re-run this step unnecessarily and so re-running with a newer engine version doesn't destroy the old one (per the Spec's `EngineVersion` principle, §11).

#### Files / Components
`src/Clarity.Analysis/GameState/{GameStateReconstructor,Models/*}.cs`; `src/Clarity.Persistence/Configurations/ReconstructedTimelineConfiguration.cs`; `src/Clarity.Worker/Jobs/AnalysisPipelineOrchestrator.cs` (introduced now as the thin coordinator that will grow through Phases 8–13, mapping Ingestion DTOs to Analysis-internal models and invoking each engine in sequence).

#### Data Model
`analysis.reconstructed_timelines(match_id, engine_version, participant_frames_json, normalized_events_json, computed_at)` — JSONB here is acceptable per Spec §12's rule (genuinely variable-shape derived data), since this is an internal cache/artifact, not a queried-by-column analytical table like `decision_points`.

#### API / Interfaces
`IGameStateReconstructor.Reconstruct(...)` — pure, synchronous, no I/O inside the function itself (I/O for reading raw JSON / writing the result happens in the orchestrator, not inside the reconstructor).

#### Business Logic
- Per Spec §8.2: continuous position between frames is `UNAVAILABLE`, never interpolated/fabricated — the reconstructor exposes only the actual per-minute snapshots, and this constraint is enforced by *not providing an interpolation API at all*, not by a runtime check.
- Events are sorted strictly by timestamp; simultaneous events (rare but possible) are kept in Riot's original relative order.

#### Edge Cases
- Remade/very short games (surrender at 15 min, early remake) → reconstructor must handle a timeline with very few frames without throwing.
- `UnknownGameEvent`s present → included in the normalized stream but tagged so downstream engines can explicitly ignore them rather than silently mis-handling them.
- Missing/null fields in a frame (observed occasionally in real Riot data for edge-case participants, e.g. an early-remake bot) → default to explicit `null`/`Unknown` in the model, never to a fabricated zero that could be misread as a real value.

#### Security Considerations
None beyond what's already covered (this module never touches secrets or makes network calls).

#### Testing Strategy
- Unit tests against the Phase 4 fixture timeline JSON (and at least one additional fixture representing a remade/very-short game).
- **This phase establishes the fixture/golden-output testing pattern** used by every subsequent analysis phase: `tests/Clarity.Analysis.FixtureTests/GameState/` gets its first real fixture match + a hand-verified expected `ReconstructedTimeline` shape, committed as a golden output JSON that future engine-version changes are diffed against.

#### Acceptance Criteria
- [ ] A full real-shaped fixture timeline reconstructs into correct per-minute participant frames (spot-checked against the raw JSON).
- [ ] All modeled event types normalize correctly; unmodeled types surface as flagged `UnknownGameEvent`s, not silent drops or crashes.
- [ ] A remade/short-game fixture reconstructs without error.
- [ ] The golden-output fixture test pattern is established and documented for reuse in Phases 8–13.

#### Claude Code Prompt — Feature 4 / Phase 7
```
PHASE 7 — GAME STATE RECONSTRUCTION

Context: Phases 0–6 are complete (bootstrap through match/timeline
ingestion). Inspect src/Clarity.Analysis (currently empty besides the
architecture-test-enforced project reference to Clarity.Domain only),
the raw match/timeline persistence from Phase 6, and the fixture JSON
files created in Phase 4 before making changes. Run `dotnet build` and
`dotnet test` to confirm a green baseline, and specifically confirm the
architecture test from Phase 1 still passes (Clarity.Analysis must not
reference Clarity.Ingestion, Clarity.Persistence, Clarity.Api, or
Clarity.AiCoach).

Goal: implement the Game State Reconstruction module described in Project
Spec Section 10.3 (pipeline step 3) — turning raw, already-persisted
Timeline JSON into a chronological, strongly-typed, queryable
representation that every later analysis engine will consume.

IMPORTANT ARCHITECTURAL CONSTRAINT: Clarity.Analysis must remain fully
decoupled from Clarity.Ingestion per the enforced dependency rules. Do NOT
reference Clarity.Ingestion's RiotApi DTOs from Clarity.Analysis. Instead:
1. Define Clarity.Analysis-internal model types under
   src/Clarity.Analysis/GameState/Models/ (ParticipantFrame,
   NormalizedGameEvent and its derived types for champion kill, ward
   placed/killed, building destroyed, monster killed, item purchased,
   skill level up, level up, plus UnknownGameEvent for anything that
   doesn't match a known type).
2. Implement IGameStateReconstructor / GameStateReconstructor with a pure
   method Reconstruct(rawTimelineJson, rawMatchJson) that deserializes the
   raw JSON strings directly (using System.Text.Json against
   Clarity.Analysis's own model types, independent of the Ingestion DTOs)
   and produces a ReconstructedTimeline containing sorted
   ParticipantFrameSeries and a chronologically sorted list of
   NormalizedGameEvent. This function must be pure — no I/O, no database
   access, no network calls inside it.
3. In src/Clarity.Worker, create (or extend if a stub exists)
   AnalysisPipelineOrchestrator — this is the coordinator that reads raw
   JSON from the database via Clarity.Persistence, calls
   IGameStateReconstructor, and persists the result. This orchestrator can
   depend on both Clarity.Analysis and Clarity.Persistence since it lives
   in Clarity.Worker, which is allowed to depend on everything.
4. In src/Clarity.Persistence, add a ReconstructedTimeline entity and
   configuration mapping to a new table
   analysis.reconstructed_timelines(match_id, engine_version,
   participant_frames_json, normalized_events_json, computed_at) — this is
   a legitimate use of JSONB per the Spec's rule (it's an internal derived
   artifact, not a queried-by-column table). Generate the migration.
5. Do NOT implement any position interpolation between frames — expose
   only the actual per-minute snapshots. This is intentional: Spec Section
   8.2 states continuous position is UNAVAILABLE and must never be
   fabricated. Do not add an interpolation method even as a convenience —
   its absence is itself the correctness guarantee.

Testing:
- Unit tests against the existing Phase 4 fixture timeline JSON, plus a
  new fixture you create representing a remade/very-short game (e.g. a
  surrender or early-remake scenario with very few frames) to test that
  edge case doesn't throw.
- Establish the fixture/golden-output test pattern now, since every later
  analysis phase reuses it: in
  tests/Clarity.Analysis.FixtureTests/GameState/, add the fixture match,
  run the reconstructor, hand-verify the output is correct by
  spot-checking specific values against the raw JSON, and commit that
  verified output as a golden JSON file. Write a test that reconstructs
  the same fixture again and asserts byte-for-byte (or semantically, if
  JSON key ordering isn't guaranteed) equality with the golden file. Add a
  short README.md in that folder explaining this pattern (what a golden
  file is, how to intentionally update one when a reconstruction rule
  legitimately changes, and that a diff here must be manually reviewed
  before being accepted) since Phases 8-13 will all follow it.

Constraints:
- Only touch src/Clarity.Analysis/GameState, src/Clarity.Persistence
  (ReconstructedTimeline only), src/Clarity.Worker
  (AnalysisPipelineOrchestrator), and the FixtureTests project.
- Do not implement the Player Knowledge Engine, Decision Engine, or any
  later analysis logic — this phase stops at a correctly reconstructed,
  persisted timeline.
- Do not add any new NuGet dependency — System.Text.Json is sufficient.

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` —
   all must pass, including the architecture test (explicitly re-run and
   confirm Clarity.Analysis still has no forbidden references).
2. Confirm the new migration applies cleanly.
3. Confirm the golden-output test passes and explain, in your summary, the
   specific values you spot-checked to hand-verify the golden file is
   correct.
4. Fix any errors before reporting completion.

Do not begin Phase 8 (Player Knowledge Engine) work in this session.

When finished, give me:
- Summary of files created/modified.
- Confirmation of all validation steps, including the architecture test.
- The specific spot-checked values used to verify the golden fixture.
- Any Timeline event type you encountered in Riot's real schema that you
  weren't confident how to classify, and how you handled it (should be
  UnknownGameEvent if genuinely uncertain, never guessed).
```

---

### Feature 5 — Player Knowledge Engine (Phase 8)

#### Objective
Implement `REQ-KNOWLEDGE-001` and `REQ-KNOWLEDGE-002`: for any (participant, timestamp) pair, produce the full `ObservationState` set distinguishing `OBSERVED` / `LAST_KNOWN` / `INFERRED` / `UNKNOWN` per Project Spec §13, with enemy-jungler last-seen tracking as the flagship worked example.

#### Requirements
`REQ-KNOWLEDGE-001`, `REQ-KNOWLEDGE-002` in full, including all sub-points of Spec §13.2 (vision, visible events, self-observation, teammate-shared information, cooldown tracking, and the explicit non-simulation of pings).

#### Dependencies
Phase 7 (Game State Reconstruction — this engine consumes `ReconstructedTimeline`, never raw JSON, per Spec §10.3 pipeline step 4).

#### Implementation Steps
1. `Clarity.Analysis/Knowledge/PlayerKnowledgeEngine.cs`: pure function `DeriveKnowledgeStates(ReconstructedTimeline, participantId) -> IReadOnlyList<ObservationState>` covering, at minimum, the three MVP subjects from Spec §13.3: enemy jungler position/last-seen, enemy summoner spell availability, enemy ward presence in the participant's own lane/river area.
2. `Knowledge/VisionModel.cs`: derives observation windows from ward placement/kill events + an approximate, documented ward-radius constant + participant frame positions in range — this is the module that answers "was X visible to team Y at time T."
3. `Knowledge/JunglerTracker.cs` (REQ-KNOWLEDGE-002 specifically): tracks the enemy jungler's `LAST_KNOWN` position and decaying "last seen N seconds ago" state as vision windows open and close.
4. `Knowledge/CooldownEstimator.cs`: summoner-spell/ultimate `ESTIMATED` state from usage timestamps + a versioned base-cooldown table (seeded manually for MVP champions/spells — **decision: hardcode a small, explicitly-versioned lookup table for summoner spells (Flash, Ignite, etc., fixed cooldowns) now; champion ultimate cooldowns are deferred to a later phase since they require a much larger, patch-versioned dataset out of scope for MVP knowledge tracking — this must be called out as a documented MVP limitation, not silently half-implemented**).
5. `Knowledge/TeammateInformationModel.cs`: implements the conservative teammate-shared-information rule from Spec §13.2, with the communication-latency assumption exposed as a single named constant (`TeammateInformationLatencySeconds`) so it can be empirically tuned later per Spec §30 Open Question 1, without touching logic.
6. Explicitly do **not** implement any ping-based information source — Spec §13.2 mandates pings are `UNAVAILABLE` and must never be simulated. Add a code comment stating this is a deliberate omission, not a gap.

#### Files / Components
`src/Clarity.Analysis/Knowledge/{PlayerKnowledgeEngine,VisionModel,JunglerTracker,CooldownEstimator,TeammateInformationModel}.cs`; `src/Clarity.Persistence/Configurations/PlayerKnowledgeStateConfiguration.cs` (table already scoped in Phase 2's migration — this phase is the first to actually write rows into it).

#### Data Model
`analysis.player_knowledge_states` exactly per Spec §12: `participant_id`, `timestamp_ms`, `subject`, `state`, `value_json`, `confidence`, `source`, `engine_version`.

#### API / Interfaces
`IPlayerKnowledgeEngine.DeriveKnowledgeStates(...)` consumed directly by the Decision Engine (Phase 9) — not exposed via a public API endpoint on its own in MVP (the Spec's `GET /api/matches/{id}/timeline` endpoint, built in Phase 14, surfaces knowledge-state as part of a combined payload, not this raw interface).

#### Business Logic
Every rule from Spec §13.1–§13.2 as deterministic/estimated logic, with the state taxonomy enforced as a closed set (`OBSERVED`, `LAST_KNOWN`, `INFERRED`, `UNKNOWN`) — no engine anywhere in the codebase is permitted to assign a fifth ad-hoc state value.

#### Edge Cases
- Participant with zero ward-placement events for an entire game segment (rare, but happens for some supports/afk-adjacent games) → vision model must degrade gracefully to mostly `UNKNOWN`, not throw.
- Enemy jungler dies and respawns → last-seen tracking must reset appropriately at the death event, not continue "last seen" from before death (a dead champion cannot be executing the pathing being inferred).
- Timestamp requested outside the match's actual duration → return `UNKNOWN` for everything, not an exception.

#### Security Considerations
None beyond standard input validation (this module never touches secrets/network).

#### Testing Strategy
- Unit tests per sub-model (`VisionModel`, `JunglerTracker`, `CooldownEstimator`, `TeammateInformationModel`) in isolation.
- **Fixture/golden-output test reproducing the exact worked example from Spec §13.3** (the "enemy jungler last seen top lane 18s ago / enemy flash UNKNOWN / enemy ward UNKNOWN" scenario) — this is the single most important test in this phase because it's the product's own headline example; if this test doesn't pass exactly, the product's core claim doesn't hold.

#### Acceptance Criteria
- [ ] `REQ-KNOWLEDGE-001` acceptance criterion met exactly: given a fixture match and a (participant, timestamp) pair, the engine returns a complete `ObservationState` set for enemy jungler position/last-seen, enemy summoner spell availability, and enemy ward presence, each tagged with state/source/confidence.
- [ ] The Spec §13.3 worked example reproduces correctly as a fixture test.
- [ ] No code path simulates ping-based information.
- [ ] Function is pure/no I/O, fully unit-testable — confirmed by tests requiring no database or network.

#### Claude Code Prompt — Feature 5 / Phase 8
```
PHASE 8 — PLAYER KNOWLEDGE ENGINE (REQ-KNOWLEDGE-001, REQ-KNOWLEDGE-002)

Context: Phases 0–7 are complete, including Game State Reconstruction.
Inspect src/Clarity.Analysis/GameState (the ReconstructedTimeline shape
from Phase 7) and the golden-output fixture test pattern established
there before making changes. Run `dotnet build` and `dotnet test` to
confirm a green baseline, including the architecture test.

Goal: implement the Player Knowledge Engine exactly as specified in
Project Spec Section 13 — this is described in the spec as Clarity's
single most important differentiating subsystem, so correctness and
fidelity to the spec matter more here than in almost any other phase.

Steps:
1. In src/Clarity.Analysis/Knowledge/, implement IPlayerKnowledgeEngine /
   PlayerKnowledgeEngine with DeriveKnowledgeStates(ReconstructedTimeline,
   participantId) -> IReadOnlyList<ObservationState>, covering at minimum
   the three MVP subjects from Spec 13.3: enemy jungler position/last-seen,
   enemy summoner spell availability, and enemy ward presence in the
   participant's own lane/river area. This must be a pure function -- no
   I/O inside it.
2. Implement VisionModel.cs: derive observation windows from ward
   placement/kill events plus participant frame positions, using an
   approximate ward-radius constant that you define explicitly and
   document with a comment citing that it's an approximation (real ward
   radius varies slightly by ward type; use a single reasonable constant
   for MVP and flag this as a tunable simplification).
3. Implement JunglerTracker.cs specifically for REQ-KNOWLEDGE-002: track
   the enemy jungler's LAST_KNOWN position, decaying into "last seen N
   seconds ago at position X" as vision windows close. Handle the death/
   respawn edge case explicitly: last-seen tracking must reset at a death
   event, since inferring pathing from a dead champion's last position is
   meaningless.
4. Implement CooldownEstimator.cs covering summoner spell cooldowns only
   for this phase (Flash, Ignite, Smite, Exhaust, Teleport, Heal, Barrier,
   Cleanse, Ghost — their fixed base cooldowns, adjusted by any Cooldown
   Reduction items/runes you can reliably read from participant data).
   Explicitly do NOT attempt champion ultimate cooldown tracking in this
   phase -- that requires a large patch-versioned per-champion dataset
   that's out of scope for MVP; add a clear TODO comment and mention this
   limitation explicitly in your final summary rather than silently
   half-implementing it.
5. Implement TeammateInformationModel.cs per Spec 13.2's conservative rule:
   credit the player with teammate-shared knowledge only when a teammate
   had direct vision AND enough time has passed for plausible
   communication. Expose the latency assumption as a single named constant
   TeammateInformationLatencySeconds (pick a reasonable default, e.g. 2-3
   seconds, and document that Spec Section 30 Open Question 1 flags this
   for future empirical tuning).
6. Do NOT implement any ping-based information source anywhere. Add an
   explicit code comment in PlayerKnowledgeEngine.cs stating this is a
   deliberate omission per Spec Section 13.2 (pings are UNAVAILABLE, never
   simulated), not a missing feature.
7. Persist ObservationState records to the existing
   analysis.player_knowledge_states table (schema already exists from
   Phase 2's migration) via a repository method in Clarity.Persistence, and
   wire this into AnalysisPipelineOrchestrator (from Phase 7) as the next
   pipeline step after reconstruction.

Testing:
- Unit tests for VisionModel, JunglerTracker, CooldownEstimator, and
  TeammateInformationModel in isolation, each with hand-constructed
  minimal timelines (not necessarily full fixture matches) that isolate
  one behavior at a time.
- THE MOST IMPORTANT TEST IN THIS PHASE: reproduce the exact worked
  example from Project Spec Section 13.3 as a fixture/golden-output test
  in tests/Clarity.Analysis.FixtureTests/Knowledge/ -- construct (or reuse
  from the Phase 7 fixture, extending it if needed) a scenario where the
  real game state is "enemy jungler in river brush, flash available,
  enemy ward active in tri-bush" but the participant's knowledge state
  should compute to "enemy jungler last seen top lane 18s ago, enemy flash
  UNKNOWN, enemy ward UNKNOWN." If your engine does not reproduce this
  example correctly, do not report the phase as complete -- debug until
  it does, since this is the product's own headline example of what the
  Knowledge Engine must do.

Constraints:
- Only touch src/Clarity.Analysis/Knowledge, the relevant
  Clarity.Persistence repository/configuration for
  player_knowledge_states (schema already exists, you're only adding
  write logic), AnalysisPipelineOrchestrator, and FixtureTests.
- Do not implement the Decision Engine or any engine beyond Knowledge in
  this phase.
- Do not add new NuGet dependencies.

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` —
   all must pass, including the architecture test and the Spec 13.3
   worked-example fixture test.
2. Explicitly report whether the worked-example test passes and show me
   the actual computed ObservationState values it produced.
3. Fix any errors before reporting completion.

Do not begin Phase 9 (Decision Engine) work in this session.

When finished, give me:
- Summary of files created/modified.
- Confirmation of all validation steps, especially the worked-example
  test.
- Explicit confirmation of the champion-ultimate-cooldown-tracking
  limitation and that it's documented, not silently missing.
- Any part of Spec Section 13 you found ambiguous and how you resolved it.
```

---

### Feature 6 — Decision Engine (Phase 9)

#### Objective
Implement `REQ-DEC-001` and `REQ-DEC-002`: detect the MVP jungle decision point types and score each on three independent levels (observable, true-state, counterfactual), with the false-positive regression suite as a merge-blocking safety net from this phase onward.

#### Requirements
`REQ-DEC-001`, `REQ-DEC-002` in full, plus the quality-classification rule from Spec §14.3 (decision quality derived from observable-score, never from outcome).

#### Dependencies
Phase 8 (Player Knowledge Engine — the Decision Engine is given knowledge-filtered state for observable scoring and full state for true-state scoring, per Spec §13.3's explicit two-column example).

#### Implementation Steps
1. `Clarity.Analysis/Decisions/DecisionPointDetector.cs`: scans a `ReconstructedTimeline` for the MVP jungle decision types from Spec §14.1 — gank, countergank, invade, counterjungle, recall, objective contest, dive, chase, rotation/pathing, reset, tempo decision, conversion-of-advantage. **Decision: implement gank, invade, objective contest, recall, and reset first as the highest-value, most-detectable subset; countergank, counterjungle, dive, chase, rotation/pathing, tempo decision, and conversion-of-advantage follow as a second sub-phase (9b) once the first subset's false-positive suite is solid** — this split is introduced because "detect 12 decision types correctly" is too large a single unit of verifiable work, per this plan's own §2.1 principle.
2. `Clarity.Analysis/Decisions/DecisionScorer.cs`: for each detected decision point, computes observable-score (using only `PlayerKnowledgeEngine` output), true-state-score (using full `ReconstructedTimeline` truth), risk/reward/opportunity-cost heuristics, and at least one scored counterfactual alternative with an explicit confidence band — never a bare number, per Spec §14.2/§18 rule reiterated at §5.
3. `Clarity.Analysis/Decisions/DecisionQualityClassifier.cs`: maps observable-score (never outcome) to the `Excellent/Good/Neutral/Questionable/Bad/Critical` taxonomy per Spec §14.3.
4. `tests/Clarity.Analysis.Tests/Decisions/FalsePositiveRegressionTests.cs`: the safety-critical suite explicitly required by Spec §14.3 and §25 — starting with the canonical case: *"a gank with high observable-probability of success that ends in death must never be classified Bad or Critical."* This test class is marked in CI configuration (Phase 19) as a required, non-skippable check on every PR touching `Clarity.Analysis`.

#### Files / Components
`src/Clarity.Analysis/Decisions/{DecisionPointDetector,DecisionScorer,DecisionQualityClassifier}.cs`; `tests/Clarity.Analysis.Tests/Decisions/{DecisionPointDetectorTests,DecisionScorerTests,FalsePositiveRegressionTests}.cs`; `tests/Clarity.Analysis.FixtureTests/Decisions/`.

#### Data Model
`analysis.decision_points` exactly per Spec §12: `type`, `observable_score`, `true_state_score`, `counterfactual_json`, `quality`, `confidence`, `engine_version`.

#### API / Interfaces
`IDecisionPointDetector` / `IDecisionScorer` consumed by the orchestrator; exposed externally via `GET /api/matches/{id}/decisions` in Phase 14.

#### Business Logic
- Quality label is a deterministic function of observable-score against fixed thresholds (document the exact thresholds chosen, e.g. score bands mapping to each of the six labels) plus a small set of override rules for specific dangerous patterns (e.g. Spec's explicit "never Bad solely due to death" rule) — implemented as an explicit, testable rule, not a magic number buried in a scoring formula.
- Alternatives (candidate set) are generated from a small rule library per decision type (e.g. for a gank: "could have farmed instead," "could have gone to the other lane," "could have recalled") — not an open-ended/AI-generated set in this phase (AI Coach only explains already-computed alternatives, per Spec §19.1; it never invents new ones).

#### Edge Cases
- Decision point detected right at match start/end boundary (e.g. a "recall" in the last 10 seconds of a surrendered game) → must not crash on missing "after" context; score with reduced confidence and note the truncation.
- Overlapping decision points (e.g. a gank that is simultaneously an invade) → each decision-point type detector runs independently; overlap is allowed and expected, not deduplicated away, since they represent genuinely different evaluable dimensions of the same moment.
- A decision point where the Knowledge Engine returned all-`UNKNOWN` inputs → observable-score must reflect that uncertainty (very low confidence, not a fabricated mid-range score).

#### Security Considerations
None beyond standard input handling.

#### Testing Strategy
- Unit tests per decision-type detector and per scoring dimension.
- Fixture/golden-output tests for each of the five Phase-9a decision types against hand-reviewed real (anonymized) matches.
- **False-positive regression suite** (Spec §14.3/§25) — this is not optional and blocks merge from this phase forward for any change touching `Clarity.Analysis.Decisions`.

#### Acceptance Criteria
- [ ] `REQ-DEC-001`: gank, invade, objective contest, recall, and reset decision points are correctly detected against fixture matches (Phase 9a scope).
- [ ] `REQ-DEC-002`: every detected decision point exposes observable-score, true-state-score, and ≥1 scored counterfactual, each with a confidence value.
- [ ] The false-positive regression suite passes, including the canonical "good decision, bad outcome" case.
- [ ] UI-facing DTOs (prepared for Phase 14) never expose a bare probability without its confidence band.

#### Claude Code Prompt — Feature 6 / Phase 9 (9a — core decision types)
```
PHASE 9a — DECISION ENGINE, CORE DECISION TYPES (REQ-DEC-001, REQ-DEC-002)

Context: Phases 0–8 are complete, including the Player Knowledge Engine
and its Spec 13.3 worked-example fixture test. Inspect
src/Clarity.Analysis/Knowledge (Phase 8) and the fixture/golden-output
pattern before making changes. Run `dotnet build` and `dotnet test` to
confirm a green baseline, paying particular attention to the Knowledge
Engine's worked-example test still passing.

Goal: implement the Decision Engine for a first subset of the MVP jungle
decision types from Project Spec Section 14.1: gank, invade, objective
contest, recall, and reset. The remaining decision types (countergank,
counterjungle, dive, chase, rotation/pathing, tempo decision, conversion-
of-advantage) are explicitly OUT OF SCOPE for this session and will be
implemented in Phase 9b once this subset's false-positive regression
suite is proven solid -- do not implement them now even if it seems easy
to extend the pattern, since each decision type needs its own fixture
validation before being trusted.

Steps:
1. In src/Clarity.Analysis/Decisions/, implement
   IDecisionPointDetector / DecisionPointDetector with a method that scans
   a ReconstructedTimeline (from Phase 7) plus the participant's
   ObservationState set (from Phase 8) and returns detected DecisionPoint
   candidates for exactly: gank, invade, objective contest, recall, reset.
   Define clear, documented heuristics for what constitutes each (e.g. a
   "gank" candidate is a jungle-role participant moving into a lane's
   vicinity followed by combat involvement with a non-jungle enemy within
   a short window -- write your actual detection heuristic clearly in code
   comments, since this logic is inherently a judgment call the Spec does
   not fully pin down at the algorithmic level, and I need to be able to
   review your specific interpretation).
2. Implement IDecisionScorer / DecisionScorer with a ScoreDecision(...)
   method computing, per detected decision point:
   - observable_score: using ONLY the participant's ObservationState
     (knowledge-filtered) at that timestamp.
   - true_state_score: using the full ReconstructedTimeline ground truth.
   - a risk/reward/opportunity-cost heuristic breakdown.
   - at least one scored counterfactual alternative (from a small,
     decision-type-specific rule library you define -- e.g. for a gank:
     "farm instead," "go to other lane," "recall instead" -- do not
     generate alternatives via any AI/LLM call in this phase; that's
     explicitly forbidden by the architecture, all of this must be
     deterministic).
   Every score must carry an explicit confidence value; never expose a
   bare probability.
3. Implement IDecisionQualityClassifier / DecisionQualityClassifier
   mapping observable_score to Excellent/Good/Neutral/Questionable/Bad/
   Critical via fixed, documented score-band thresholds you define
   explicitly (write them as named constants, not magic numbers), PLUS an
   override rule implementing the Spec's explicit example: a decision with
   high observable-probability of success must never be classified Bad or
   Critical purely because the outcome was negative.
4. Persist DecisionPoint results to the existing analysis.decision_points
   table via a repository method, and wire this as the next step in
   AnalysisPipelineOrchestrator after the Knowledge Engine step.

Testing -- this is the most safety-critical testing in the whole project,
treat it accordingly:
1. Unit tests per decision-type detector using hand-constructed minimal
   timelines isolating one pattern at a time.
2. Fixture/golden-output tests for each of the five decision types against
   real (anonymized) fixture matches, following the Phase 7/8 pattern.
3. Create tests/Clarity.Analysis.Tests/Decisions/
   FalsePositiveRegressionTests.cs and implement, at minimum, this exact
   test: construct a fixture scenario for a gank with a HIGH observable
   probability of success (e.g. enemy has no visible escape, ally has CC
   up, wave state favors the gank per the player's own knowledge state)
   that nonetheless results in the player's death (e.g. because the enemy
   had a flash the player had no way of knowing about). Assert the
   resulting DecisionQuality is NOT Bad and NOT Critical. Add a second
   test for the inverse: a low-observable-probability gank that
   coincidentally succeeds must not be classified Excellent or Good purely
   because of the outcome. These two tests are the concrete implementation
   of Project Spec Section 14.3's core promise and Principle 1
   (decision quality != outcome) -- they must pass, and if your detector/
   scorer logic makes them fail, fix the logic, do not weaken the test.

Constraints:
- Only touch src/Clarity.Analysis/Decisions, the decision_points
  repository/configuration, AnalysisPipelineOrchestrator, and the relevant
  test projects.
- Do not implement countergank, counterjungle, dive, chase, rotation/
  pathing, tempo decision, or conversion-of-advantage detection in this
  session.
- Do not call any AI/LLM service anywhere in this phase -- all scoring is
  deterministic/heuristic per the architecture.
- Do not add new NuGet dependencies.

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` —
   all must pass, including the false-positive regression tests.
2. Explicitly show me the observable_score, true_state_score, and quality
   label your engine produced for the "good decision, bad outcome" fixture
   scenario.
3. Fix any errors before reporting completion -- if a false-positive test
   fails, this phase is NOT done; keep iterating on the scoring/
   classification logic until it passes.

Do not begin Phase 9b (remaining decision types) or Phase 10 (Error
Engine) work in this session.

When finished, give me:
- Summary of files created/modified.
- Confirmation of all validation steps, with explicit results for the two
  false-positive regression tests.
- Your documented detection heuristic for each of the five decision types
  implemented, so I can review the judgment calls you made.
- Any part of Spec Section 14 you found ambiguous and how you resolved it.
```

**Phase 9b prompt** follows the identical structure and constraints as 9a, scoped to the remaining seven decision types (countergank, counterjungle, dive, chase, rotation/pathing, tempo decision, conversion-of-advantage), and is not reproduced in full here to avoid duplication — construct it by copying the 9a prompt and substituting the decision-type list and phase number, per the instruction pattern established above. It must not begin until 9a's false-positive suite is green.

---

### Feature 7 — Error Engine & Strength Engine (Phase 10)

#### Objective
Implement `REQ-ERROR-001` (error taxonomy classification with evidence) and `PLAN-STRENGTH-001` (the mirrored strength-detection pipeline required by Spec §11/Principle 6), both as deterministic post-processors over Decision Engine output.

#### Requirements
`REQ-ERROR-001`; `PLAN-STRENGTH-001`.

#### Dependencies
Phase 9 (both 9a and 9b — full decision-type coverage should exist before error/strength classification is considered complete, though the pipeline can be built and tested against the 9a subset first).

#### Implementation Steps
1. `Clarity.Analysis/Errors/ErrorTaxonomy.cs`: the closed set of codes from Spec §15.1 (`TEMPO_ERROR`, `PATHING_ERROR`, `GANK_ERROR`, `OBJECTIVE_ERROR`, `VISION_ERROR`, `INFORMATION_ERROR`, `MECHANICAL_ERROR`, `POSITIONING_ERROR`, `OVERFORCE`/`GREED`, `CHASE`, `RESET_ERROR`, `RESOURCE_ALLOCATION_ERROR`, `ADVANTAGE_CONVERSION_ERROR`) as an enum, each with a rule mapping from `DecisionPoint` + `DecisionQuality` patterns to a taxonomy code.
2. `Clarity.Analysis/Errors/ErrorClassifier.cs`: for each `Bad`/`Critical`/`Questionable` decision point, determine taxonomy code, severity, evidence bundle (linked events + knowledge-state snapshot), probable cause, and confidence — never a bare label, per Spec §15.
3. `Clarity.Analysis/Errors/StrengthClassifier.cs`: the mirrored pipeline for `Excellent`/`Good` decision points and other positive signals (good timing, good map reading, consistent good farming) — same evidence/confidence rigor, explicitly built to the same standard as errors per Principle 6.
4. Enforce the mechanical/decision/information/execution error separation from Spec §15.1's callout as **distinct, non-overlapping taxonomy dimensions** — a unit test specifically asserts a fixture "missed skillshot in a correctly-decided engage" classifies as `MECHANICAL_ERROR`, not `GANK_ERROR`.

#### Files / Components
`src/Clarity.Analysis/Errors/{ErrorTaxonomy,ErrorClassifier,StrengthClassifier}.cs`; `analysis.errors` table (schema exists from Phase 2) gets a companion `analysis.strengths` table (add via new migration this phase, following the same column shape).

#### Data Model
`analysis.errors` per Spec §12 exactly; `analysis.strengths` mirrors it (`decision_point_id`, `taxonomy_code` — a parallel positive-signal taxonomy, `evidence_json`, `confidence`).

#### API / Interfaces
Consumed by Pattern Engine (Phase 11); exposed via `GET /api/matches/{id}/insights` in Phase 14.

#### Business Logic
Taxonomy assignment is rule-based against `DecisionPoint` attributes (type, quality, scoring breakdown) and `NormalizedGameEvent` context — no ML, no AI, fully deterministic per Principle 4.

#### Edge Cases
- A decision point with multiple plausible error codes (e.g. a bad gank that's also a positioning error) → allow multiple `Error` records per `DecisionPoint` rather than forcing a single label, since real mistakes are often compound.
- Very low confidence classification (knowledge state was mostly `UNKNOWN`) → still classify, but with confidence reflecting that, never suppressed silently (Principle 3: facts first).

#### Security Considerations
None.

#### Testing Strategy
Unit + fixture/golden-output tests per taxonomy code, including the explicit mechanical-vs-decision-vs-information-vs-execution separation test described above.

#### Acceptance Criteria
- [ ] Every `Bad`/`Critical`/`Questionable` decision point in fixture matches produces ≥1 correctly-classified `Error` record with full evidence.
- [ ] Every `Excellent`/`Good` decision point produces a corresponding `Strength` record with equal rigor.
- [ ] The mechanical/decision/information/execution separation test passes.

#### Claude Code Prompt — Feature 7 / Phase 10
```
PHASE 10 — ERROR ENGINE & STRENGTH ENGINE (REQ-ERROR-001, PLAN-STRENGTH-001)

Context: Phases 0–9 (9a and, if completed, 9b) are done. Inspect
src/Clarity.Analysis/Decisions and its fixture tests before making
changes. Run `dotnet build` and `dotnet test` to confirm a green baseline,
including the false-positive regression suite from Phase 9.

Goal: implement the Error Engine (REQ-ERROR-001) and its mirrored Strength
Engine (required by Project Spec Section 11 / Principle 6, tracked in this
plan as PLAN-STRENGTH-001), both as deterministic post-processors over
Decision Engine output, per Spec Section 15.

Steps:
1. In src/Clarity.Analysis/Errors/, define ErrorTaxonomy.cs as an enum with
   exactly these codes from Spec Section 15.1: TEMPO_ERROR, PATHING_ERROR,
   GANK_ERROR, OBJECTIVE_ERROR, VISION_ERROR, INFORMATION_ERROR,
   MECHANICAL_ERROR, POSITIONING_ERROR, OVERFORCE_GREED, CHASE,
   RESET_ERROR, RESOURCE_ALLOCATION_ERROR, ADVANTAGE_CONVERSION_ERROR.
2. Implement IErrorClassifier / ErrorClassifier: for every DecisionPoint
   classified Bad, Critical, or Questionable by the Decision Engine,
   determine one or more applicable taxonomy codes (a single decision can
   have multiple error codes if genuinely compound), severity, an evidence
   bundle (references to the specific NormalizedGameEvents and
   ObservationState snapshot that justify the classification), a probable
   cause string, and a confidence score. Pay special attention to keeping
   MECHANICAL_ERROR, INFORMATION_ERROR, and GANK_ERROR-type
   decision-category errors as genuinely separate dimensions -- a missed
   skillshot inside an otherwise well-decided engage must classify as
   MECHANICAL_ERROR, not as an error on the engage decision itself. Write
   a specific unit test proving this separation using a fixture where the
   decision to engage was correct (high observable score) but a skillshot
   was missed.
3. Implement IStrengthClassifier / StrengthClassifier as the mirrored
   pipeline: for every DecisionPoint classified Excellent or Good, and for
   other positive signals you can detect deterministically (consistently
   good farming efficiency, good timing on objective calls, good map
   reading evidenced by knowledge-state-informed decisions), produce
   Strength records with the same evidence/confidence rigor as errors.
   Do not make this a lightweight afterthought -- Project Spec Principle 6
   explicitly requires strengths be identified as aggressively as
   weaknesses; hold this engine to the identical standard of evidence and
   testing as ErrorClassifier.
4. Add a Strength entity + analysis.strengths table (new migration)
   mirroring the errors table shape from Spec Section 12.
5. Wire both classifiers into AnalysisPipelineOrchestrator as the next
   pipeline steps after Decision scoring.

Testing:
- Unit + fixture/golden-output tests per taxonomy code (both error and
  strength) against real fixture matches.
- The mechanical/decision/information/execution separation test described
  above -- this must pass before the phase is considered done.
- A compound-error test: a fixture decision point that should produce more
  than one Error record, confirming the data model supports and correctly
  produces multiple codes per decision point.

Constraints:
- Only touch src/Clarity.Analysis/Errors, the new Strength entity/
  migration, AnalysisPipelineOrchestrator, and relevant test projects.
- Do not implement the Pattern Engine (that's Phase 11) -- this phase
  produces per-match Error/Strength records only, no cross-match
  aggregation.
- No AI/LLM calls anywhere in this phase.

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` —
   all must pass.
2. Confirm the new migration applies cleanly.
3. Show me the specific fixture result proving the mechanical/decision
   error separation works correctly.
4. Fix any errors before reporting completion.

Do not begin Phase 11 (Pattern Engine) work in this session.

When finished, give me:
- Summary of files created/modified.
- Confirmation of all validation steps.
- Confirmation that StrengthClassifier received equal implementation and
  testing effort to ErrorClassifier, not a token afterthought.
- Any taxonomy edge case you found ambiguous and how you resolved it.
```

---

### Feature 8 — Pattern Engine (Phase 11)

#### Objective
Implement `REQ-PATTERN-001`: cross-match recurring pattern detection over ≥10 analyzed matches, with occurrence count, games-affected ratio, trend, and impact — reproducing exactly the Spec §16 worked example.

#### Requirements
`REQ-PATTERN-001` in full.

#### Dependencies
Phase 10 (persisted Error/Strength records across multiple matches for one player).

#### Implementation Steps
1. `Clarity.Analysis/Patterns/PatternEngine.cs`: groups persisted `Error`/`Strength` records by taxonomy code, champion, role, game-phase, and advantage-state; computes occurrence count, games-affected ratio, linear-slope trend, and impact (derived from average severity/confidence).
2. Runs as a **separate, explicitly triggerable pipeline stage**, not automatically after every single match analysis — per Spec §16, it requires a minimum sample (`default 10` matches, configurable) and re-running it after every 1-match ingestion would be wasteful; the Worker schedules pattern re-computation after each ingestion batch completes, not after each individual match.
3. Persist to `profile.patterns` exactly per Spec §12.

#### Files / Components
`src/Clarity.Analysis/Patterns/{PatternEngine,PatternGrouping,TrendCalculator}.cs`; `analysis.errors`/`analysis.strengths` are the read source (no schema change here beyond `profile.patterns`, already scoped in Phase 2).

#### Data Model
`profile.patterns(player_id, taxonomy_code, occurrences, games_affected, games_sampled, trend, impact, root_cause_id [nullable, wired in Phase 12], prevention_rule_id [nullable, wired in Phase 12])`.

#### API / Interfaces
Consumed by Prevention Engine (Phase 12) and Champion Advisor style-profile inputs indirectly; exposed via `GET /api/player/patterns` in Phase 14.

#### Business Logic
Purely statistical — no LLM involvement (Principle 4). Reproducible: re-running pattern computation against the same underlying Error/Strength records (same engine version) must produce identical output (a determinism test enforces this explicitly).

#### Edge Cases
- Fewer than the configured minimum sample size (<10 matches) → engine returns an explicit "insufficient data" result, not a pattern list computed on too little evidence.
- A taxonomy code that occurred in exactly 1 game → still computable (occurrence=1, games_affected=1/N), but flagged with low statistical confidence rather than hidden.

#### Security Considerations
None.

#### Testing Strategy
Integration test seeding ≥10 fixture matches' worth of Error/Strength records and asserting the engine reproduces the exact Spec §16 worked example numbers (19 occurrences / 14 of 20 games / 0.95 avg / Increasing trend / High impact) when fed equivalent synthetic input constructed to match that example.

#### Acceptance Criteria
- [ ] Given ≥10 analyzed matches, the engine returns a ranked pattern list with all required fields, reproducible from stored records without re-running match analysis.
- [ ] The Spec §16 worked example reproduces exactly against matching synthetic input.
- [ ] Insufficient-sample-size case is explicitly handled, not silently computed on weak data.

#### Claude Code Prompt — Feature 8 / Phase 11
```
PHASE 11 — PATTERN ENGINE (REQ-PATTERN-001)

Context: Phases 0–10 are done, including Error/Strength classification.
Inspect src/Clarity.Analysis/Errors and the analysis.errors/
analysis.strengths tables before making changes. Run `dotnet build` and
`dotnet test` to confirm a green baseline.

Goal: implement REQ-PATTERN-001 exactly per Project Spec Section 16 --
cross-match recurring pattern detection.

Steps:
1. In src/Clarity.Analysis/Patterns/, implement IPatternEngine /
   PatternEngine with a method ComputePatterns(playerId, minimumSample =
   10) that reads persisted Error and Strength records across all of a
   player's analyzed matches, groups them by taxonomy code (and, where
   relevant, by champion / role / game-phase / advantage-state as
   sub-dimensions per Spec 16), and computes: occurrence count, games-
   affected ratio (games with >=1 occurrence / games sampled), a trend
   (linear regression slope over the sampled window's chronological order,
   classified as Increasing/Stable/Decreasing against a threshold you
   define and document), and an impact score derived from the average
   severity/confidence of the underlying decision points.
2. If the player has fewer than minimumSample analyzed matches, return an
   explicit InsufficientDataResult rather than computing a pattern list --
   do not silently compute on too little evidence.
3. Make this a purely statistical computation -- no AI/LLM call anywhere
   in this phase, per Project Spec Principle 4 and Section 16's explicit
   statement that pattern detection has zero LLM involvement.
4. Persist results to the existing profile.patterns table via a
   repository method. Wire PatternEngine into AnalysisPipelineOrchestrator
   as a stage that runs after an ingestion BATCH completes (not after each
   individual match) -- add a coordination point in the Worker's ingestion
   job (from Phase 6) that triggers pattern recomputation once a batch
   finishes, rather than running it redundantly on every single match.

Testing:
- Unit tests for the grouping and trend-calculation logic in isolation.
- An integration test that seeds synthetic Error records across 20
  fixture-derived matches constructed specifically to reproduce the
  Project Spec Section 16 worked example ("low-value ganks: 19
  occurrences, 14/20 games affected, 0.95 average, Increasing trend, High
  impact") and asserts your engine's output matches those exact numbers
  for that synthetic scenario. This is the acceptance bar for this phase.
- A determinism test: run ComputePatterns twice against the same
  underlying data and assert identical output.
- A test for the insufficient-sample-size case (e.g. 5 matches) returning
  the explicit InsufficientDataResult rather than a computed pattern list.

Constraints:
- Only touch src/Clarity.Analysis/Patterns, the pattern repository/
  persistence wiring, AnalysisPipelineOrchestrator (and the ingestion
  batch-completion trigger point in Clarity.Worker), and relevant test
  projects.
- Do not implement the Prevention Engine or Root Cause Analysis (Phase
  12) -- root_cause_id and prevention_rule_id on the patterns table stay
  null from this phase, populated later.
- No new NuGet dependencies; implement the trend calculation (simple
  linear regression slope) by hand, it's a small amount of math and
  doesn't warrant a statistics library for this use case.

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` —
   all must pass.
2. Show me the exact output your engine produced for the Spec Section 16
   worked-example reproduction test, compared side-by-side against the
   spec's numbers.
3. Fix any errors before reporting completion.

Do not begin Phase 12 (Prevention Engine) work in this session.

When finished, give me:
- Summary of files created/modified.
- Confirmation of all validation steps including the worked-example
  reproduction.
- The trend-classification threshold you chose and your reasoning.
- Any open question about pattern grouping granularity you'd want
  confirmed.
```

---

### Feature 9 — Prevention Engine & Root Cause Analysis (Phase 12)

#### Objective
Implement `PLAN-ROOTCAUSE-001` (Symptom→Pattern→Cause→Root Cause chain, Spec §17.1), `REQ-PREVENTION-001` (rule generation from recurring pattern), and `PLAN-PREVENTION-002` (training goal tracking and automatic rule retirement, Spec §17.2).

#### Requirements
`REQ-PREVENTION-001`; `PLAN-ROOTCAUSE-001`; `PLAN-PREVENTION-002`.

#### Dependencies
Phase 11 (Pattern Engine output is the direct input to root-cause inference).

#### Implementation Steps
1. `Clarity.Analysis/Prevention/RootCauseRuleLibrary.cs`: a deterministic rule library mapping pattern characteristics to causes (e.g. "≥70% of flagged ganks occurred within 10s of a wave-push event" → wave-state-cause rule), exactly matching the Spec §17.1 worked example as its first implemented rule.
2. `Clarity.Analysis/Prevention/RootCauseEngine.cs`: applies the rule library first; only when no rule matches with sufficient confidence does it fall back to a hook for AI-assisted causal hypothesis — **this phase implements the deterministic path fully and defines the fallback interface (`IAiCausalHypothesisProvider`) but stubs its implementation with a "not yet available, returns UNKNOWN root cause" default**, since the real AI-backed implementation depends on `Clarity.AiCoach`, which per the architecture Root Cause Engine (`Clarity.Analysis`) must never directly depend on — the actual wiring of an AI-backed fallback happens in Phase 15 via a thin adapter registered from `Clarity.Worker`, not by `Clarity.Analysis` calling `Clarity.AiCoach` directly.
3. `Clarity.Analysis/Prevention/PreventionRuleGenerator.cs`: template-driven rule generation keyed by root-cause code, reproducing the Spec §17.2 `RULE #03` worked example exactly for its matching root cause.
4. `Clarity.Analysis/Prevention/TrainingGoalTracker.cs`: tracks an accepted `PreventionRule` as an active `TrainingGoal`, monitors the originating pattern's trend (from Phase 11), and proposes retirement once trend sustains `Decreasing` for a configurable window.

#### Files / Components
`src/Clarity.Analysis/Prevention/{RootCauseRuleLibrary,RootCauseEngine,IAiCausalHypothesisProvider,PreventionRuleGenerator,TrainingGoalTracker}.cs`.

#### Data Model
`root_causes`, `prevention_rules`, `training_goals` tables (scoped in Phase 2's domain model, first populated here); `profile.patterns.root_cause_id`/`prevention_rule_id` foreign keys populated from this phase onward.

#### API / Interfaces
Exposed via `GET /api/training/current` and `POST /api/training/goals` in Phase 14.

#### Business Logic
Symptom→Pattern is fully deterministic (Phase 11's own output). Pattern→Cause is rule-first, AI-fallback (stubbed this phase). Rule retirement is trend-driven and automatic, never requiring manual dismissal, per Spec §17.2.

#### Edge Cases
- A pattern with no matching root-cause rule and the AI fallback stub active → `RootCause` record still created with `Unknown`/low-confidence state, never silently dropped (Principle 3/7: unknown must remain unknown, but visible as such).
- A `TrainingGoal` whose underlying pattern's trend reverses (goes back to `Increasing` after briefly `Decreasing`) → retirement proposal is withdrawn, not force-completed.

#### Security Considerations
None.

#### Testing Strategy
Unit + integration tests reproducing both Spec §17.1 and §17.2 worked examples exactly; a trend-reversal test for the retirement-withdrawal edge case.

#### Acceptance Criteria
- [ ] Spec §17.1's exact worked example (bad gank → ganks into pushed waves → doesn't evaluate wave state → prioritizes immediate action) reproduces from equivalent synthetic pattern input.
- [ ] Spec §17.2's exact `RULE #03` reproduces from the matching root cause.
- [ ] A `TrainingGoal` is correctly proposed for retirement when its pattern's trend sustains `Decreasing`, and the proposal withdraws on trend reversal.

#### Claude Code Prompt — Feature 9 / Phase 12
```
PHASE 12 — PREVENTION ENGINE & ROOT CAUSE ANALYSIS
(REQ-PREVENTION-001, PLAN-ROOTCAUSE-001, PLAN-PREVENTION-002)

Context: Phases 0–11 are done, including the Pattern Engine. Inspect
src/Clarity.Analysis/Patterns and the profile.patterns table before
making changes. Run `dotnet build` and `dotnet test` to confirm a green
baseline.

Goal: implement Root Cause Analysis and the Prevention Engine exactly per
Project Spec Section 17 (both 17.1 and 17.2).

Steps:
1. In src/Clarity.Analysis/Prevention/, implement RootCauseRuleLibrary.cs:
   a deterministic set of rules mapping Pattern characteristics to causes.
   Implement, as your first and canonical rule, the exact Spec 17.1
   example: a pattern of "ganks into pushed waves" (occurring in >=70% of
   flagged low-value-gank instances within 10 seconds of a wave-push
   event) maps to the cause "doesn't evaluate wave state before
   committing," which further maps to the root cause "prioritizes
   immediate action over map-state check." Add at least two more rules of
   your own design for other pattern types from the Error taxonomy, using
   the same evidence-threshold style.
2. Implement IRootCauseEngine / RootCauseEngine: applies
   RootCauseRuleLibrary first; if no rule matches with sufficient
   confidence, falls back to a hook. Define an interface
   IAiCausalHypothesisProvider (in Clarity.Analysis, since Clarity.Analysis
   must never directly reference Clarity.AiCoach per the architecture
   rules) and, for THIS phase only, register a
   DefaultUnavailableCausalHypothesisProvider that simply returns an
   explicit "root cause unknown, no rule matched, AI fallback not yet
   available" result -- do not attempt to wire real AI logic here, that
   happens in Phase 15 via a Clarity.Worker-level adapter that implements
   this interface using Clarity.AiCoach, keeping Clarity.Analysis itself
   AI-free per the architecture test from Phase 1.
3. Implement PreventionRuleGenerator.cs: template-driven rule generation
   keyed by root-cause code. Implement, as your canonical example, the
   exact Spec 17.2 RULE #03: "Before ganking: 1. Check wave state, 2.
   Check allied CC availability, 3. Check enemy jungler information.
   Require 2 of 3 conditions. Goal: reduce low-value ganks below
   0.5/game." This must be generated automatically when the root cause
   from step 1's canonical example is detected.
4. Implement TrainingGoalTracker.cs: accepts a PreventionRule as an active
   TrainingGoal, and on each new Pattern computation for that player
   (triggered from Phase 11's pipeline stage), checks whether the
   originating pattern's trend has sustained Decreasing for a configurable
   window (define this as a named constant, e.g. 3 consecutive pattern
   recomputations), and if so marks the goal as "proposed for retirement"
   (do not auto-delete it -- proposal only, matching the spec's framing
   that Clarity "proposes" retirement). If the trend reverses back to
   Increasing after a retirement proposal but before confirmation,
   withdraw the proposal.

Testing:
- Unit + integration tests reproducing the exact Section 17.1 and 17.2
  worked examples from synthetic pattern input matching those examples.
- A trend-reversal test for TrainingGoalTracker's proposal-withdrawal
  behavior.
- A test confirming that when no rule matches and the default AI-fallback
  provider is used, the resulting RootCause is explicitly marked
  unknown/low-confidence, never silently omitted.

Constraints:
- Only touch src/Clarity.Analysis/Prevention, the root_causes/
  prevention_rules/training_goals persistence wiring, and relevant test
  projects.
- Do NOT implement any real AI-backed causal hypothesis logic in this
  phase -- that is explicitly Phase 15's responsibility, wired from
  Clarity.Worker, not from Clarity.Analysis. Confirm via the architecture
  test that Clarity.Analysis still has zero reference to Clarity.AiCoach
  after your changes.
- Do not implement the Champion Advisor (Phase 13).

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`,
   and explicitly re-run the architecture test — all must pass.
2. Show me the exact output reproducing both the Section 17.1 and 17.2
   worked examples.
3. Fix any errors before reporting completion.

Do not begin Phase 13 (Champion Advisor) or Phase 15 (AI Coach) work in
this session.

When finished, give me:
- Summary of files created/modified.
- Confirmation of all validation steps, including the architecture test.
- The two additional root-cause rules you designed beyond the canonical
  example, and your reasoning for each.
- Confirmation that IAiCausalHypothesisProvider is a clean seam ready for
  Phase 15 to implement without further changes to Clarity.Analysis.
```

---

### Feature 10 — Champion Advisor (Phase 13)

#### Objective
Implement `REQ-CHAMPION-001`: compute a Champion Fit Score per Spec §18, combining player performance profile, player style profile, and champion characteristic reference data, bucketed into BEST FIT / POTENTIAL / CHALLENGE / AVOID with meta-strength kept as a separate explicit axis.

#### Requirements
`REQ-CHAMPION-001` in full.

#### Dependencies
Phase 9 (Decision Engine — style-profile signals like aggression/gank quality come from decision data), raw Match-V5 stats from Phase 6 (performance-profile signals).

#### Implementation Steps
1. `Clarity.ChampionAdvisor/PlayerPerformanceProfile.cs` / `PlayerStyleProfile.cs`: computed from persisted match stats + Decision Engine output respectively, per Spec §18.1's (a) and (b).
2. `Clarity.ChampionAdvisor/ChampionReferenceData.cs`: a versioned, manually-curated seed dataset (per Spec §18.1(c)) for a deliberately small MVP champion set — **decision: seed exactly the jungle champion pool relevant to the developer's own dogfooding (a curated ~15–20 champion subset, not all 160+ champions) for MVP, explicitly documented as an intentional scope reduction, with the data structure designed to scale to the full roster later without a redesign**.
3. `Clarity.ChampionAdvisor/FitScoreEngine.cs`: combines the three inputs into a Fit Score, keeping meta-strength (a separately-sourced, clearly labelled field — for MVP, a manually-curated/static value per champion, not live-scraped) as an explicit separate axis from player-fit, per Spec §18.1's explicit "never collapse the two" rule.
4. `Clarity.ChampionAdvisor/RecommendationBucketer.cs`: BEST FIT / POTENTIAL / CHALLENGE / AVOID classification with an explicit "why this champion" / "what to improve" explanation derived from the Fit Score breakdown (structured data only — the AI Coach in Phase 15 turns this into prose, this phase produces the structured facts it will explain).

#### Files / Components
`src/Clarity.ChampionAdvisor/{PlayerPerformanceProfile,PlayerStyleProfile,ChampionReferenceData,FitScoreEngine,RecommendationBucketer}.cs`; `champion.champion_profiles`, `champion.champion_recommendations` tables.

#### Data Model
Per Spec §12's `champion` schema; `ChampionProfile` (reference data, versioned by patch) and `ChampionRecommendation` (per-player, computed) entities from Phase 1's domain model.

#### API / Interfaces
Exposed via `GET /api/champions/recommendations` in Phase 14.

#### Business Logic
Fit Score composition explicitly documented (weights/formula) so it's reviewable and testable, not a black box; meta-strength never blended into the same number as player-fit (a unit test asserts a champion with high meta-strength and low player-fit does not receive an inflated overall recommendation).

#### Edge Cases
- Player profile insufficiently sampled (< some minimum matches on a role) → recommendations still compute but flagged with reduced confidence, not withheld entirely.
- Champion reference data missing for a champion outside the curated MVP subset → that champion is simply not recommended (not an error), and this scope limit is documented, not silently inconsistent.

#### Security Considerations
None.

#### Testing Strategy
Unit tests per profile computation and the Fit Score formula; a fixture test reproducing at least one BEST FIT, one POTENTIAL, one CHALLENGE, and one AVOID classification from constructed player-profile inputs; the meta-strength-vs-fit separation test above.

#### Acceptance Criteria
- [ ] `REQ-CHAMPION-001`: ranked BEST FIT/POTENTIAL/CHALLENGE/AVOID list produced with a stated reason for at least one recommendation per bucket.
- [ ] Meta-strength and player-fit are verifiably never collapsed into one number.
- [ ] Curated MVP champion subset is documented as an intentional scope decision in code comments and this plan's tracking.

#### Claude Code Prompt — Feature 10 / Phase 13
```
PHASE 13 — CHAMPION ADVISOR (REQ-CHAMPION-001)

Context: Phases 0–12 are done. Inspect src/Clarity.Analysis/Decisions
(style-profile source data) and the raw match stats persisted since Phase
6 (performance-profile source data) before making changes. Run
`dotnet build` and `dotnet test` to confirm a green baseline.

Goal: implement REQ-CHAMPION-001 exactly per Project Spec Section 18.

Steps:
1. In src/Clarity.ChampionAdvisor/, implement PlayerPerformanceProfile.cs
   computing winrate, KDA, CS/gold/XP per minute, kill/objective
   participation, split by game-phase, from persisted match stats.
2. Implement PlayerStyleProfile.cs computing aggression, farming/scaling
   lean, gank frequency/quality (sourced from the Decision Engine's own
   output per Spec 18.1, not raw stats alone), skirmish/teamfight
   participation, and risk tolerance.
3. Implement ChampionReferenceData.cs as a versioned, manually-curated
   dataset. For MVP, seed exactly a curated subset of ~15-20 jungle
   champions (your choice of which, favoring commonly-played, well-
   understood champions so the reference data is easier to validate
   manually) rather than the full champion roster -- document this
   explicitly as an intentional MVP scope reduction in a code comment and
   in your final summary, and design the data structure (a simple typed
   record per champion: mechanical difficulty, macro difficulty,
   skillshot dependency, combo complexity, team dependency, scaling,
   snowball potential) so adding more champions later is pure data entry,
   not a redesign. Include a separate, explicitly-labelled meta_strength
   field per champion (a static value for MVP, not live-scraped -- add a
   comment noting this would need a real data source before any patch-
   sensitive production use).
4. Implement FitScoreEngine.cs combining performance profile + style
   profile + champion characteristics into a documented, reviewable
   formula (write out the exact weighting/combination logic clearly, this
   is not a black box) producing a Fit Score. Critically: keep
   meta_strength as a completely separate output field, never blended
   into the Fit Score itself -- write a unit test that constructs a
   champion with high meta_strength and low player-fit and asserts its
   overall Fit Score reflects poor fit regardless of meta strength.
5. Implement RecommendationBucketer.cs classifying each champion into
   BEST_FIT / POTENTIAL / CHALLENGE / AVOID based on the Fit Score, and
   producing structured "why this champion" and "what to improve"
   explanation data (structured facts, e.g. which specific style/skill
   dimensions matched or didn't -- not prose; prose generation is Phase
   15's job for the AI Coach to produce FROM this structured data).

Testing:
- Unit tests for each profile computation and for the Fit Score formula
  with clearly constructed inputs.
- A fixture test producing at least one champion recommendation in each of
  the four buckets from constructed player-profile inputs.
- The meta-strength-vs-fit separation test described in step 4.

Constraints:
- Only touch src/Clarity.ChampionAdvisor, the champion.champion_profiles/
  champion.champion_recommendations persistence wiring, and relevant test
  projects.
- Do not implement the API endpoint (Phase 14) or any AI-generated prose
  (Phase 15) in this session -- this phase stops at structured Fit Score
  and bucketed recommendation data.
- No AI/LLM calls anywhere in this phase.

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` —
   all must pass.
2. Show me one example recommendation from each of the four buckets,
   including the structured "why"/"what to improve" data.
3. Fix any errors before reporting completion.

Do not begin Phase 14 (API layer) work in this session.

When finished, give me:
- Summary of files created/modified.
- Confirmation of all validation steps.
- The exact list of ~15-20 champions you seeded and why you chose them.
- Confirmation the meta-strength/player-fit separation test passes and an
  example showing the separation concretely.
```

---

### Feature 11 — API Layer (Phase 14)

#### Objective
Implement `REQ-API-001` in full: the complete REST surface from Project Spec §20, exposing every read-side module built in Phases 5–13 plus the on-demand ingestion trigger stub from Phase 6, as a coherent, versioned, OpenAPI-documented API.

#### Requirements
`REQ-API-001`, `PLAN-API-READ-001`, `PLAN-API-PROFILE-001`, and the full endpoint table from Spec §20.

#### Dependencies
Every prior analysis phase (5–13) for the data each endpoint serves.

#### Implementation Steps
1. One controller per resource group under `Clarity.Api/Controllers/`: `AccountsController` (extends the Phase 5 stub with the ingestion-trigger endpoint), `MatchesController` (`GET /api/v1/matches`, `/{id}`, `/{id}/timeline`, `/{id}/decisions`, `/{id}/insights`), `AnalysisController` (`POST /api/v1/analysis/run`, `GET /api/v1/analysis/{id}`), `PlayerController` (`GET /api/v1/player/profile`, `/patterns`, `/strengths`, `/progress`), `ChampionsController` (`GET /api/v1/champions/recommendations`), `TrainingController` (`GET /api/v1/training/current`, `POST /api/v1/training/goals`), `DuoController` (`GET /api/v1/duo/{duoId}/insights` — **implemented as a stub returning 501 Not Implemented with a clear message, since duo-queue analysis is explicitly V1/post-MVP per `PLAN-DUO-001`; the route exists now so the frontend/API contract is stable, the logic does not**), `CoachController` (`POST /api/v1/coach/ask` — stubbed identically pending Phase 15).
2. `Clarity.Contracts/*` DTOs for every request/response shape, matching the Spec §20 table exactly; explicit rule enforced by code review/tests: **any DTO exposing a probability or score must also expose its confidence field — no bare-number response types are permitted** (this is the concrete implementation of the Spec's "never present a bare probability" rule at the API boundary).
3. Swashbuckle-generated OpenAPI spec at `/swagger` / `/swagger.json`; a contract test diffs the generated spec against a committed snapshot so accidental breaking changes are caught in CI.
4. Consistent error-response shape (`ProblemDetails`, RFC 7807) across all controllers, with domain exceptions from earlier phases (`AccountAlreadyLinkedException`, `AccountNotFoundException`, `InsufficientDataResult`, etc.) mapped centrally via an exception-handling middleware, not ad-hoc try/catch per action.

#### Files / Components
`src/Clarity.Api/Controllers/*.cs`; `src/Clarity.Contracts/**/*.cs`; `src/Clarity.Api/Middleware/ExceptionHandlingMiddleware.cs`; `tests/Clarity.Api.IntegrationTests/Controllers/*.cs`.

#### Data Model
No new tables — this phase is purely the presentation/contract layer over Phases 5–13's persistence.

#### API / Interfaces
The full table from Spec §20, versioned under `/api/v1`.

#### Business Logic
None new — this phase composes and exposes existing engine output; any "business logic" appearing in a controller beyond simple orchestration/mapping is a code-review flag (logic belongs in `Clarity.Analysis`/`Clarity.ChampionAdvisor`, not `Clarity.Api`).

#### Edge Cases
- Requesting a match/report for a match ID that exists but belongs to a different player → 403, not 404 (avoid leaking existence vs. ownership as distinguishable signals is a Phase 18 hardening concern, but the correct status code is set now).
- Requesting `/api/v1/player/patterns` before the Phase 11 minimum sample size is met → 200 with the `InsufficientDataResult` shape, not an error.
- `POST /api/v1/analysis/run` on a match already at the current engine version → idempotent no-op response, not a duplicate re-analysis.

#### Security Considerations
Full JWT auth is Phase 18; this phase continues using the Phase 5 placeholder header check consistently across all new controllers (explicitly flagged again in this phase's prompt, since it's easy to forget on new controllers), and adds the ownership-scoping rule (a player can only query their own linked accounts/matches) even with the placeholder auth, since that scoping logic is part of the endpoint contract, not an auth-mechanism detail.

#### Testing Strategy
Integration tests (Testcontainers) per controller/endpoint, covering success, not-found, ownership-violation, and insufficient-data paths; the OpenAPI-snapshot contract test.

#### Acceptance Criteria
- [ ] Every endpoint in Spec §20's table is implemented and returns the documented shape.
- [ ] No DTO exposes a bare probability without a confidence field (verified by a reflection-based test scanning `Clarity.Contracts` for `double`/`decimal` properties named like `*Score`/`*Probability` and asserting a sibling `*Confidence` property exists).
- [ ] OpenAPI spec generates successfully and the snapshot contract test passes.

#### Claude Code Prompt — Feature 11 / Phase 14
```
PHASE 14 — API LAYER (REQ-API-001)

Context: Phases 0–13 are done, covering ingestion through the Champion
Advisor. Inspect src/Clarity.Api (currently just the health endpoint and
AccountsController's link endpoint from Phases 3 and 5) and every
analysis-engine module built so far before making changes. Run
`dotnet build` and `dotnet test` to confirm a green baseline.

Goal: implement the complete REST API surface from Project Spec Section
20 (REQ-API-001), exposing all previously-built engines.

Steps:
1. Create/extend controllers under src/Clarity.Api/Controllers/:
   - AccountsController: add POST /api/v1/accounts/{id}/ingest triggering
     the on-demand ingestion entry point from Phase 6.
   - MatchesController: GET /api/v1/matches, GET /api/v1/matches/{id}, GET
     /api/v1/matches/{id}/timeline, GET /api/v1/matches/{id}/decisions,
     GET /api/v1/matches/{id}/insights.
   - AnalysisController: POST /api/v1/analysis/run, GET
     /api/v1/analysis/{id}.
   - PlayerController: GET /api/v1/player/profile, GET
     /api/v1/player/patterns, GET /api/v1/player/strengths, GET
     /api/v1/player/progress.
   - ChampionsController: GET /api/v1/champions/recommendations.
   - TrainingController: GET /api/v1/training/current, POST
     /api/v1/training/goals.
   - DuoController: GET /api/v1/duo/{duoId}/insights -- implement this as
     an explicit 501 Not Implemented stub with a clear JSON message
     stating duo-queue analysis is planned for V1/post-MVP (per Project
     Spec roadmap Section 28b) -- do NOT implement real duo analysis
     logic, that is out of scope for this entire plan.
   - CoachController: POST /api/v1/coach/ask -- also an explicit 501 stub
     for now, real implementation is Phase 15.
2. In src/Clarity.Contracts/, define request/response DTOs for every
   endpoint above, matching the shapes implied by each engine's existing
   domain output. ENFORCE THIS RULE: any DTO property representing a
   probability or score MUST have a corresponding confidence property
   (e.g. ObservableScore + ObservableScoreConfidence) -- no bare-number
   response types anywhere. Write a reflection-based test in
   Clarity.Api.IntegrationTests that scans all types in Clarity.Contracts
   for double/decimal properties whose name ends in "Score" or
   "Probability" and asserts a sibling property ending in "Confidence"
   exists on the same type -- this test enforces the Project Spec's
   explicit "never present a bare probability" rule at compile-review
   time, permanently, for all future DTOs too.
3. Add Swashbuckle.AspNetCore, configure OpenAPI generation, and add a
   contract test that generates the spec and diffs it against a committed
   snapshot file (committing the current snapshot as part of this phase),
   so future accidental breaking changes are caught in CI.
4. Add ExceptionHandlingMiddleware mapping domain exceptions from earlier
   phases (AccountAlreadyLinkedException, AccountNotFoundException,
   InsufficientDataResult-style results, etc.) to consistent
   ProblemDetails (RFC 7807) responses with correct status codes:
   ownership violations -> 403, not-found -> 404, insufficient data ->
   200 with an explicit "insufficient data" response shape (not an error
   at all), rate-limited-upstream -> 503.
5. Continue using the Phase 5 placeholder X-Player-Id header auth check
   consistently across ALL new controllers -- do not forget it on any new
   endpoint, and add ownership-scoping logic (a player can only query
   their own linked accounts/matches/profile) even with this placeholder
   mechanism, since that scoping is part of the endpoint contract itself,
   not just an auth-mechanism detail to defer.

Testing:
- Integration tests (Testcontainers) per controller covering success,
  not-found, ownership-violation (403), and insufficient-data paths where
  relevant.
- The DTO confidence-field reflection test described in step 2.
- The OpenAPI snapshot contract test described in step 3.

Constraints:
- Only touch src/Clarity.Api, src/Clarity.Contracts, and their test
  projects. You may need thin read methods added to existing repositories
  in Clarity.Persistence if a query genuinely doesn't exist yet -- if so,
  add only the minimal method needed, do not restructure existing
  repositories.
- Do not implement real duo-queue analysis or real AI Coach logic in this
  phase -- both are explicit stubs as described above.
- Do not implement full JWT authentication (Phase 18) -- continue with
  the placeholder header check, clearly flagged.

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` —
   all must pass, including the new reflection-based DTO test and the
   OpenAPI snapshot test.
2. Hit each endpoint manually (curl or the Swagger UI) against a locally
   running stack with seeded fixture data and confirm sensible responses.
3. Fix any errors before reporting completion.

Do not begin Phase 15 (AI Coach) or Phase 16 (Frontend) work in this
session.

When finished, give me:
- Summary of files/controllers/DTOs created.
- Confirmation of all validation steps.
- The full list of endpoints implemented vs. stubbed, matched against the
  Spec Section 20 table, so I can visually confirm 100% coverage.
- Any endpoint contract detail the Spec left ambiguous and how you
  resolved it.
```

---

### Feature 12 — AI Coach (Phase 15)

#### Objective
Implement `REQ-AI-001`: an explanation-only layer over already-materialized structured Insight/Pattern/Decision data, with hard guardrails preventing it from asserting anything the deterministic engines didn't already compute, plus the real `IAiCausalHypothesisProvider` adapter deferred from Phase 12.

#### Requirements
`REQ-AI-001` in full, including the guardrail behaviors from Spec §19.2.

#### Dependencies
Phase 14 (API layer's structured DTOs are what the Coach is allowed to see); Phase 12 (the `IAiCausalHypothesisProvider` seam it now implements).

#### Implementation Steps
1. `Clarity.AiCoach/CoachService.cs`: accepts a natural-language question + `playerId`, retrieves only already-computed structured DTOs (via `Clarity.Contracts` types, read through `Clarity.Persistence` — **not** raw Timeline JSON, enforced by the architecture test extended this phase to also assert `Clarity.AiCoach` never references `Clarity.Analysis`'s raw-JSON-handling internals, only `Clarity.Contracts`/`Clarity.Domain`), and composes a response via an LLM call.
2. `Clarity.AiCoach/Guardrails/ClaimVerifier.cs`: post-processes every LLM response, extracting factual claims (numeric probability, quality label, root cause) and verifying each is traceable to a specific Insight/Pattern/Decision ID actually present in the context sent to the model — responses failing verification are rejected and retried with a stricter prompt, not silently shown to the user.
3. `Clarity.AiCoach/Guardrails/SystemPromptTemplates.cs`: the explicit system prompt forbidding invention of any numeric probability, quality label, or root cause not already present in the structured input, and requiring an explicit "cannot determine" response when structured data for a question is genuinely absent (per Spec §19.2 and the Spec's error-handling policy, §47-equivalent).
4. `Clarity.Worker/Adapters/AiCausalHypothesisAdapter.cs`: the real implementation of Phase 12's `IAiCausalHypothesisProvider` seam, calling `Clarity.AiCoach` from the Worker composition root — this is the only place in the codebase where a Root-Cause-Engine-triggered AI call happens, keeping `Clarity.Analysis` itself AI-free.
5. Wire `POST /api/v1/coach/ask` (stubbed in Phase 14) to `CoachService`.
6. `tests/Clarity.AiCoach.Evals/`: the evaluation harness — a golden dataset of (structured insight set → expected coach-answer characteristics), an automated hallucination check reusing `ClaimVerifier`, and a confidence-calibration check tracked as a regression metric across runs (store eval results as a committed/tracked artifact so drift is visible over time, not just a pass/fail gate).

#### Files / Components
`src/Clarity.AiCoach/{CoachService,Guardrails/ClaimVerifier,Guardrails/SystemPromptTemplates}.cs`; `src/Clarity.Worker/Adapters/AiCausalHypothesisAdapter.cs`; `src/Clarity.Api/Controllers/CoachController.cs` (un-stubbed); `tests/Clarity.AiCoach.Evals/*`.

#### Data Model
No new persisted tables beyond an optional `ai_coach_interactions` audit log (question, response, cited-insight-IDs, timestamp) — recommended for the eval harness's future dataset growth and for debugging guardrail rejections, added this phase as a lightweight table.

#### API / Interfaces
`POST /api/v1/coach/ask` — request `{ playerId, question }`, response `{ answer, citedInsightIds[] }`.

#### Business Logic
Zero classification logic lives here — `CoachService` is retrieval + prompt composition + guardrail verification only, never independent scoring.

#### Edge Cases
- Question with no relevant structured data available (e.g. asking about chat/pings, which Clarity never captures) → the guardrail-enforced "cannot determine" response, not a speculative answer.
- LLM provider outage/timeout → `CoachController` returns 503 with a clear message, never a degraded/hallucinated fallback answer.
- A response that partially passes verification (some claims traceable, one isn't) → the entire response is rejected and regenerated, not partially redacted (partial redaction risks producing confusing/broken prose).

#### Security Considerations
Only structured, already-anonymizable data is sent to the LLM provider (no raw PUUID, no raw chat/name data) per Spec §22; provider API key handled with the same secrets discipline as the Riot API key (Phase 3/18).

#### Testing Strategy
Unit tests for `ClaimVerifier` against constructed pass/fail LLM-response examples; the eval harness itself, run as part of the CI suite per Phase 19's testing roadmap (not on every commit — see §8, it's a slower suite run on a defined cadence).

#### Acceptance Criteria
- [ ] `REQ-AI-001`: responses are traceable to specific stored Insight/Pattern/Decision records; the eval harness rejects any response asserting a fact absent from the input context.
- [ ] The four minimum AI Coach questions from Spec §27 MVP Definition point 8 ("Why did I lose match X?", "What am I doing repeatedly?", "What am I good at?", "Am I improving?") each produce a passing eval example.
- [ ] `Clarity.Analysis` remains free of any `Clarity.AiCoach` reference (architecture test still passes).

#### Claude Code Prompt — Feature 12 / Phase 15
```
PHASE 15 — AI COACH (REQ-AI-001)

Context: Phases 0–14 are done, including the full API layer. Inspect
src/Clarity.Contracts (the structured DTOs the Coach is allowed to see),
src/Clarity.Analysis/Prevention/IAiCausalHypothesisProvider (the seam from
Phase 12), and src/Clarity.AiCoach (currently empty besides its project
reference) before making changes. Run `dotnet build` and `dotnet test` to
confirm a green baseline, including the architecture test.

Goal: implement REQ-AI-001 exactly per Project Spec Section 19, with the
guardrails from 19.2 as hard, tested constraints, not aspirational
comments.

Steps:
1. In src/Clarity.AiCoach/, implement CoachService.cs: AskAsync(playerId,
   question) retrieves ONLY already-materialized structured data via
   Clarity.Contracts DTOs (read through Clarity.Persistence repositories),
   never raw Timeline JSON and never by calling into Clarity.Analysis's
   internal reconstruction/classification logic directly -- it consumes
   already-computed, already-persisted output only. Compose an LLM call
   (use the Anthropic Claude API, per the Project Spec's technology
   decision table; read the API key from configuration using the same
   secrets pattern as the Riot API key) with a system prompt (see step 2)
   and the relevant structured context.
2. In Guardrails/SystemPromptTemplates.cs, write the system prompt
   EXPLICITLY forbidding the model from inventing any numeric probability,
   quality label, or root cause not already present in the provided
   structured context, and explicitly requiring the model to state it
   cannot determine an answer when the relevant structured data is absent
   (e.g. a question about chat or pings, which Clarity never captures) --
   rather than speculating. Require the model to cite the specific
   Insight/Pattern/Decision ID backing every factual claim it makes.
3. In Guardrails/ClaimVerifier.cs, implement a post-processing step that
   parses the LLM's cited IDs and cross-checks each against the IDs
   actually present in the context that was sent to the model for that
   request. If ANY cited ID doesn't correspond to something actually in
   context, OR if the response makes an assertion with no citation at all
   where the question required one, reject the response and retry once
   with a stricter prompt reminding the model of the citation requirement.
   If it fails twice, return the guardrail-enforced "cannot determine"
   response rather than showing a possibly-hallucinated answer.
4. In src/Clarity.Worker/Adapters/, implement AiCausalHypothesisAdapter.cs
   as the real implementation of IAiCausalHypothesisProvider from Phase
   12, calling into Clarity.AiCoach from the Worker (which is allowed to
   depend on everything) -- register this adapter in the Worker's DI
   container so Phase 12's Root Cause Engine now has a real AI fallback
   path, while Clarity.Analysis itself remains completely unaware of
   Clarity.AiCoach's existence.
5. Un-stub CoachController's POST /api/v1/coach/ask endpoint from Phase
   14, wiring it to CoachService.
6. Add a lightweight ai_coach_interactions table (question, response,
   cited_insight_ids as a simple array/JSONB, timestamp, player_id) for
   audit/debugging and future eval-dataset growth.
7. In tests/Clarity.AiCoach.Evals/, build the evaluation harness: a small
   golden dataset (start with the four MVP-required questions from Project
   Spec Section 27 point 8 -- "Why did I lose match X?", "What am I doing
   repeatedly?", "What am I good at?", "Am I improving?" -- each paired
   with a constructed structured-insight context and a description of
   what a valid answer must and must not contain), an automated check
   reusing ClaimVerifier's logic to catch hallucinated citations, and a
   simple pass/fail report per example that gets written to a tracked
   output file (so eval results are visible as an artifact over time, not
   just a CI green/red signal).

Testing:
- Unit tests for ClaimVerifier against hand-constructed passing and
  failing LLM-response examples (a response with a valid citation, a
  response with a fabricated citation ID, a response with an uncited
  factual claim).
- The eval harness itself, covering the four MVP questions at minimum.
- A test confirming CoachController returns 503 (not a fabricated answer)
  when the LLM provider call fails/times out -- simulate this with a fake
  HTTP handler for the LLM provider, following the same fake-handler
  pattern established in Phase 4.

Constraints:
- Only touch src/Clarity.AiCoach, src/Clarity.Worker/Adapters (the new
  AiCausalHypothesisAdapter), src/Clarity.Api/Controllers/CoachController
  (un-stubbing it), the new ai_coach_interactions table/migration, and
  relevant test projects.
- Do not modify Clarity.Analysis in this phase beyond what's needed to
  confirm the IAiCausalHypothesisProvider interface from Phase 12 is
  correctly implemented against -- if you find the interface needs a
  signature change to be usable, stop and tell me rather than making a
  unilateral breaking change to a Phase 12 contract.
- After all changes, explicitly re-run the architecture test and confirm
  Clarity.Analysis still has zero reference to Clarity.AiCoach.

After implementing:
1. Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`,
   and the architecture test specifically — all must pass.
2. Run the eval harness and show me the pass/fail result for each of the
   four MVP questions.
3. Fix any errors before reporting completion. If any eval example fails,
   this phase is not done -- iterate on the guardrail/prompt logic until
   it passes, do not weaken the eval to make it pass.

Do not begin Phase 16 (Frontend) work in this session.

When finished, give me:
- Summary of files created/modified.
- Confirmation of all validation steps, including the architecture test
  and the eval harness results.
- The exact system prompt text you used, so I can review it.
- Any open question about LLM provider configuration (model choice,
  timeout values, retry policy) you'd want confirmed.
```

---

### Feature 13 — Frontend: Dashboard, Match Report, Timeline, Champion Advisor UI, Training UI (Phase 16)

#### Objective
Implement `REQ-UI-001` and the supporting UI requirements (`PLAN-DASHBOARD-001`, `PLAN-CHAMPION-UI-001`, `PLAN-TRAINING-UI-001`): a Next.js/TypeScript frontend covering the dashboard, match report with interactive timeline, Champion Advisor view, and Training mode view, per Project Spec §41 brand direction and §20/§25/§18 functional content.

#### Requirements
`REQ-UI-001`; `PLAN-DASHBOARD-001`; `PLAN-CHAMPION-UI-001`; `PLAN-TRAINING-UI-001`.

#### Dependencies
Phase 14 (API layer — the frontend is a pure consumer of `/api/v1/*`, never talks to the database or Riot directly).

#### Implementation Steps
1. Scaffold `frontend/` as a Next.js 15 App Router project (TypeScript, Tailwind for styling per the Spec's minimalist navy/white/blue direction from §3 and §41 — no component library beyond Tailwind utilities unless a genuine need arises, consistent with the Spec's "no gamer-cliché aesthetics" brand direction).
2. `frontend/app/dashboard/page.tsx`: winrate, decision quality, top strength, top weakness, current focus, most improved, recurring pattern — reading from `GET /api/v1/player/profile`, `/patterns`, `/strengths`, `/training/current`, matching the exact fields in Spec §25's dashboard mock.
3. `frontend/app/matches/[id]/page.tsx`: full match report (result, decision quality breakdown, strengths, errors, key moments, root causes, timeline) from `GET /api/v1/matches/{id}` + `/insights` + `/decisions`.
4. `frontend/app/matches/[id]/timeline/` (or an embedded component within the match report page — **decision: embed as a component, not a separate route, since Spec §17's interactive timeline is described as part of the match report experience, not a standalone page**): renders the kills/objectives/errors/good-decisions/recalls/ganks visual timeline from Spec §17, with click-to-jump-to-decision-detail interaction; replay-deep-link button appears only when the desktop agent (Phase 17) reports a matching local file, degrading gracefully (hidden, not a broken link) otherwise.
5. `frontend/app/champions/page.tsx`: BEST FIT/POTENTIAL/CHALLENGE/AVOID bucketed champion list from `GET /api/v1/champions/recommendations`, each card showing the "why"/"what to improve" structured explanation from Phase 13, rendered as readable prose composed client-side from the structured fields (not requiring an AI Coach call just to render a recommendation card — the AI Coach is for open-ended Q&A, not mandatory for baseline UI rendering).
6. `frontend/app/training/page.tsx`: current focus, goal metrics, progress, matching Spec §15's training-mode mock.
7. A shared `frontend/lib/api-client.ts` typed API client generated (or hand-written matching) the OpenAPI spec from Phase 14, so DTO shape drift between frontend and backend is caught early.

#### Files / Components
`frontend/app/{dashboard,matches/[id],champions,training}/page.tsx` and supporting components under `frontend/components/`; `frontend/lib/api-client.ts`; `frontend/lib/theme.ts` (navy/blue/white palette constants matching Spec §3).

#### Data Model
None — frontend is stateless beyond React state/query-cache (React Query or SWR — **decision: use SWR for its simplicity and small footprint, appropriate for a solo-developer project over React Query's larger feature surface which isn't needed here**).

#### API / Interfaces
Pure consumer of the Phase 14 API surface; no new backend endpoints introduced by this phase.

#### Business Logic
None — all classification/scoring logic already happened server-side; the frontend only renders and lets the user navigate/interact (timeline click-to-jump, training goal accept/dismiss actions calling existing `POST /api/v1/training/goals`).

#### Edge Cases
- API returns an `InsufficientDataResult` for patterns (Phase 11's edge case) → dashboard shows an explicit "not enough matches analyzed yet, X of 10 needed" state, not a broken/empty chart.
- Match report requested for a match still mid-analysis (`POST /api/v1/analysis/run` in progress) → a polling/loading state, not a broken page.
- No champion recommendations available (e.g. brand-new account with almost no data) → explicit empty state, not a blank page.

#### Security Considerations
JWT (once Phase 18 lands) stored appropriately (httpOnly cookie preferred over `localStorage` for the access token, per standard frontend security practice — implemented in Phase 18 alongside real backend auth, this phase can scaffold the auth-context plumbing against the Phase 5/14 placeholder header mechanism and swap the storage/attachment mechanism in Phase 18 without a UI redesign).

#### Testing Strategy
Component tests (Vitest + React Testing Library) for key components (dashboard cards, timeline, champion recommendation cards); Playwright E2E covering the happy path "view dashboard → open a match report → see the interactive timeline → view champion recommendations."

#### Acceptance Criteria
- [ ] `REQ-UI-001`: match report + interactive timeline render correctly against real API data from a fixture-seeded backend.
- [ ] Dashboard renders all fields from Spec §25's mock using real (not mock) data, per the Spec's MVP Definition point 9.
- [ ] Champion Advisor and Training UIs render correctly against real API data.
- [ ] E2E happy-path test passes.

#### Claude Code Prompt — Feature 13 / Phase 16
```
PHASE 16 — FRONTEND: DASHBOARD, MATCH REPORT, TIMELINE, CHAMPION ADVISOR,
TRAINING UI (REQ-UI-001, PLAN-DASHBOARD-001, PLAN-CHAMPION-UI-001,
PLAN-TRAINING-UI-001)

Context: Phases 0–15 are done, including the full API layer and AI Coach.
Inspect the frontend/ directory (currently just a placeholder from Phase
0) and the Phase 14 OpenAPI spec (available at /swagger/v1/swagger.json
when the API is running) before making changes. Start the backend stack
via docker compose to have a live API to develop against; seed it with
fixture data if a seeding mechanism exists, or use the fixture matches
from earlier phases' test data as a reference for realistic shapes.

Goal: implement REQ-UI-001 and the dashboard/champion/training UI
requirements exactly per Project Spec Sections 17, 18, 20, 25, 41 (brand
direction).

Steps:
1. Scaffold frontend/ as a Next.js 15 App Router project with TypeScript
   and Tailwind CSS. Set up a theme following Project Spec Section 3/41's
   brand direction precisely: navy (#0B1F3A), primary blue (#123A6B),
   accent blue (#4A7FC7), white/off-white surfaces, minimal modern SaaS
   aesthetic -- explicitly avoid any "gamer" visual clichés (no neon, no
   RGB gradients, no aggressive esports typography) per the spec's
   explicit brand constraints.
2. Build frontend/lib/api-client.ts: a typed client for the Phase 14 API
   surface. Generate types from the OpenAPI spec if you have a working
   codegen approach available (e.g. openapi-typescript), or hand-write
   matching TypeScript interfaces if that's more reliable in this
   environment -- your call, but the types must accurately match the real
   API response shapes, not be guessed.
3. Build app/dashboard/page.tsx rendering exactly the fields from Project
   Spec Section 25's dashboard mock: winrate, decision quality, top
   strength, top weakness, current focus, most improved, recurring
   pattern -- sourced from real API calls to /api/v1/player/profile,
   /patterns, /strengths, /training/current. Handle the
   InsufficientDataResult case explicitly: if the API indicates not enough
   matches are analyzed yet, show a clear "X of 10 matches analyzed" state
   instead of a broken or empty chart.
4. Build app/matches/[id]/page.tsx: the full match report (result,
   decision quality breakdown, strengths, errors, key moments, root
   causes) from /api/v1/matches/{id}, /insights, /decisions. Embed an
   interactive timeline component (not a separate route) rendering kills,
   objectives, errors, good decisions, recalls, and ganks along a time
   axis per Project Spec Section 17, with click-to-jump behavior that
   scrolls to / highlights the corresponding decision detail on the same
   page. Include a "View in Replay" button that is HIDDEN (not shown as a
   disabled/broken link) unless a desktop-agent-reported local replay file
   is available -- for this phase, since the desktop agent is Phase 17,
   simply gate this button behind a feature flag / not-yet-available state
   that you can wire to the real signal later.
5. Build app/champions/page.tsx: the BEST FIT / POTENTIAL / CHALLENGE /
   AVOID bucketed champion recommendation list from
   /api/v1/champions/recommendations, rendering the structured "why"/
   "what to improve" explanation data as readable prose composed directly
   from those structured fields client-side -- do not call the AI Coach
   endpoint just to render this page; that's for open-ended Q&A only.
6. Build app/training/page.tsx: current training focus, goal metrics, and
   progress per Project Spec Section 15's training-mode mock, with an
   action to accept/dismiss a proposed prevention rule calling the
   existing POST /api/v1/training/goals endpoint.
7. Use SWR for data fetching/caching (a lightweight choice appropriate for
   a solo-developer project) -- do not add React Query or a heavier state
   management library unless you hit a concrete limitation with SWR.
8. Handle empty/loading/error states explicitly on every page (no
   champion recommendations yet, match still analyzing, API error) rather
   than letting any page render blank or crash.

Testing:
- Component tests (Vitest + React Testing Library) for the dashboard
  cards, the timeline component, and champion recommendation cards,
  covering both populated and empty/insufficient-data states.
- A Playwright E2E test covering the happy path: load the dashboard, open
  a match report, interact with the timeline (click an event, confirm the
  corresponding decision detail is highlighted), navigate to the champion
  recommendations page and confirm all four buckets render.

Constraints:
- Only touch the frontend/ directory and, if strictly necessary, add a CI
  workflow step for frontend build/test (coordinate with the existing
  .github/workflows/ci.yml rather than creating a second, disconnected
  workflow file).
- Do not modify any backend (src/) code in this phase -- if you discover
  an API response shape that doesn't match what the frontend needs, tell
  me rather than silently changing the backend contract from a frontend
  session.
- Do not implement real JWT authentication UI flows (login/logout forms)
  in this phase -- Phase 18 handles real auth; for now, continue against
  the placeholder X-Player-Id mechanism with a simple hardcoded/dev-mode
  value, clearly flagged as temporary.

After implementing:
1. Run the frontend's build (`npm run build`), lint, and test commands —
   all must pass.
2. Run the Playwright E2E test against the full docker-compose stack with
   the frontend running alongside it, and confirm it passes.
3. Fix any errors before reporting completion.

Do not begin Phase 17 (Desktop Agent) work in this session.

When finished, give me:
- Summary of pages/components created.
- Confirmation of all validation steps, including the E2E test.
- Screenshots or a description of how each page looks/behaves if you're
  able to capture that, so I can sanity-check the visual direction matches
  the brand guidance.
- Any API response shape you found awkward to consume from the frontend
  that you'd want reconsidered in a future backend iteration (do not
  change it yourself this session).
```

---

### Feature 14 — Desktop Agent: Replay Deep-Link (Phase 17)

#### Objective
Implement `REQ-REPLAY-001`: a minimal .NET desktop agent that detects a locally-available `.rofl` file matching a given match ID and hands off to the League client's own replay launch mechanism at an approximate timestamp — with **zero** parsing of the file's contents, per the Project Spec §9's explicit `NOT FEASIBLE` verdict on deep replay parsing.

#### Requirements
`REQ-REPLAY-001` in full, respecting the Spec §9.4 scope boundary precisely.

#### Dependencies
Phase 6 (match IDs to resolve against local files); Phase 16 (frontend's gated "View in Replay" button needs a real signal to wire to).

#### Implementation Steps
1. `desktop/ClarityAgent/ReplayFileLocator.cs`: scans the default (and configurable) League `Replays` directory for `.rofl` files, extracting the match ID from the filename (Riot's default naming convention embeds it) — **no parsing of file contents beyond the filename/OS-level file listing**, per the Spec's explicit scope limit.
2. `desktop/ClarityAgent/ReplayLauncher.cs`: invokes the League client's existing replay-launch mechanism (the same OS-level "open with League client" action a user gets from double-clicking a `.rofl` file, or the client's own command-line launch parameter if one is documented and stable — **decision: use the simple, well-established "double-click equivalent" OS file-association launch rather than any undocumented command-line flag, since the Spec's whole rationale for this feature is avoiding exactly the kind of undocumented-interface fragility that sank full replay parsing**) at an approximate timestamp if the client supports a launch-time seek parameter, otherwise simply opens the replay and lets the user seek manually (graceful degradation, not a hard requirement).
3. `desktop/ClarityAgent/ClarityAgentTrayApp.cs`: a minimal system-tray background process (per Spec §26 "background service" consideration) that periodically reports which of the player's recent match IDs have a locally-available replay file, via a small local HTTP endpoint the frontend (Phase 16) polls to decide whether to show the "View in Replay" button.
4. Explicitly **no** network calls to Clarity's backend uploading file contents — the agent only ever reports "yes/no, this match ID has a local file" and a file path used for local OS launch, per Spec §9.4/§22 security constraints.

#### Files / Components
`desktop/ClarityAgent/{ReplayFileLocator,ReplayLauncher,ClarityAgentTrayApp}.cs`; a small local-only HTTP listener (e.g. `HttpListener` or a minimal Kestrel instance bound to `localhost` only) exposing `GET /local-replays?matchIds=...`.

#### Data Model
None persisted server-side; the agent is entirely local-state.

#### API / Interfaces
Local-only HTTP endpoint (`localhost`-bound, not exposed to the network) consumed by the frontend running in the user's own browser on the same machine.

#### Business Logic
None beyond file-existence/filename-matching — deliberately, per the Spec's feasibility verdict.

#### Edge Cases
- No League installation found at the default path → agent reports zero available replays gracefully, doesn't crash or spam errors.
- `.rofl` file present but for a patch different from the currently-installed client (the file will fail to open in League itself, not in Clarity's agent) → the agent still reports it as "available" (it can't know in advance it'll fail) but this is documented as a known limitation, matching Spec §9.1's note that old replays become unplayable after client updates.
- Match ID requested that was never played on this machine → reports unavailable, not an error.

#### Security Considerations
The local HTTP listener binds to `localhost` only, never `0.0.0.0`; no authentication needed for a localhost-only, read-only, non-sensitive-data endpoint, but this scope limitation is documented explicitly so it's never accidentally exposed more broadly in a future change.

#### Testing Strategy
Unit tests for `ReplayFileLocator`'s filename-parsing logic against constructed directory listings (no real League installation needed for CI); manual E2E validation (documented as a manual step, since it requires an actual League client installation, which CI does not have) confirming the end-to-end "click View in Replay → League client opens the correct replay" flow on a real developer machine.

#### Acceptance Criteria
- [ ] `REQ-REPLAY-001`: given a match ID with a corresponding local `.rofl` file, the agent correctly identifies it and can launch it; given a match ID with no local file, it correctly reports unavailable.
- [ ] No file content parsing occurs anywhere in the agent's code (verified by code review — there should be no code reading past the filename/OS metadata of any `.rofl` file).
- [ ] The local HTTP endpoint is `localhost`-only.

#### Claude Code Prompt — Feature 14 / Phase 17
```
PHASE 17 — DESKTOP AGENT: REPLAY DEEP-LINK (REQ-REPLAY-001)

Context: Phases 0–16 are done, including the frontend's gated "View in
Replay" button placeholder. Inspect desktop/ (currently a placeholder
directory from Phase 0) and the frontend's replay-button gating logic
from Phase 16 before making changes. This phase does not depend on the
backend API or database at all -- it's a standalone local agent.

Goal: implement REQ-REPLAY-001 EXACTLY within the scope boundary defined
by Project Spec Section 9.4 -- this is a best-effort deep-link feature,
NOT a replay parser. Section 9.3 of the spec explicitly rules full replay
parsing NOT FEASIBLE for production; this phase must not attempt anything
beyond filename-based file location and OS-level launch handoff.

Steps:
1. Create a new .NET project desktop/ClarityAgent (a console/worker-style
   app, not a full GUI framework -- a system tray presence is enough,
   consider System.Windows.Forms's NotifyIcon for a minimal tray icon if
   targeting Windows, which is the correct target platform since League
   of Legends and its replay files are Windows/Mac-only and the .rofl
   default directory convention is OS-specific -- confirm which OS(es)
   to target and default to Windows given that's this developer's
   environment for League itself).
2. Implement ReplayFileLocator.cs: scans the default League Replays
   directory (typically under the user's Documents folder, but must be
   configurable since users can change this) for .rofl files, and
   extracts the Riot match ID from each filename using Riot's default
   naming convention. Do NOT open, read, decrypt, or parse the contents
   of any .rofl file beyond what the OS file listing (name, size,
   modified date) already gives you -- this is a hard constraint from the
   Project Spec's feasibility research, not a simplification you're free
   to relax later.
3. Implement ReplayLauncher.cs: given a local file path, launches it via
   the OS's default file-association mechanism (the same thing that
   happens when a user double-clicks the .rofl file) -- use
   System.Diagnostics.Process.Start with UseShellExecute = true, which
   triggers the OS file association rather than any undocumented League
   client command-line interface. If you want to attempt a
   timestamp-seek parameter, only do so if you can find this genuinely
   documented as a stable, current League client launch parameter -- if
   you are not confident such a parameter is real and stable, do NOT
   guess at one; simply launch the replay and let the user seek manually,
   and note this limitation clearly in your summary.
4. Implement ClarityAgentTrayApp.cs: a minimal system tray background
   process exposing a small local-only HTTP endpoint (bind explicitly to
   localhost / 127.0.0.1, never 0.0.0.0) at GET /local-replays?matchIds=
   a,b,c returning which of the given match IDs have a locally-available
   replay file. This is the signal the Phase 16 frontend will poll to
   decide whether to show its "View in Replay" button.
5. Add a launch-on-startup / tray-icon-with-quit-option UX minimally --
   this doesn't need to be polished, it needs to be functional and not
   surprising to the user (visible tray icon, clear way to quit).

Testing:
- Unit tests for ReplayFileLocator's filename-parsing logic against
  constructed fake directory listings (create temp directories with
  fake .rofl-named files in a test, no real League installation needed).
- Unit tests for the local HTTP endpoint's request/response handling
  (mock the file locator, test the endpoint logic in isolation).
- Document, in a README.md under desktop/, that full end-to-end
  validation (confirming a real League client actually opens a real
  replay when launched this way) requires a manual test on a machine with
  League of Legends installed, since this cannot be part of automated CI
  -- provide clear manual test steps.

Constraints:
- Only touch the desktop/ directory.
- Do NOT implement any .rofl file content parsing, decryption, or
  chunk/keyframe reading -- if you find yourself writing code that opens
  a .rofl file's binary contents for any reason beyond confirming it
  exists, stop, you have gone out of scope.
- Do NOT have the agent make any network call to Clarity's backend
  server uploading file contents or file paths -- it only serves its
  local-only HTTP endpoint for the frontend running on the same machine
  to poll.
- Do not add a heavy GUI framework (WPF/Avalonia) unless System.Windows.
  Forms' NotifyIcon genuinely can't do a basic tray icon -- keep this
  lightweight.

After implementing:
1. Run `dotnet build` for the new project and confirm it succeeds.
2. Run the unit tests and confirm they pass.
3. Confirm (by code review, explicitly stated in your summary) that no
   code path reads .rofl file contents beyond OS-level metadata.
4. Fix any errors before reporting completion.

Do not attempt any Phase 18+ (security hardening, observability, CI/CD,
documentation, final integration) work in this session.

When finished, give me:
- Summary of files created.
- Confirmation of validation steps, and explicit confirmation of the
  no-content-parsing constraint.
- The manual E2E test steps documented in desktop/README.md, so I can run
  them myself on a machine with League installed.
- Which OS(es) you targeted and why, and any limitation around the
  timestamp-seek behavior you'd want confirmed against current League
  client behavior before relying on it.
```

---

## 7. Claude Code Prompts — Chronological Index

Every prompt's canonical, full text lives inline in the section referenced below — this index exists so the whole sequence is visible in one place without duplicating several thousand lines of prompt text a second time. Copy each prompt from its linked section when you reach that point in execution.

| # | Phase | Prompt location | One-line objective |
|---|---|---|---|
| 1 | 0 | §4.9 | Bootstrap repository structure, tooling, CI skeleton |
| 2 | 1 | §5 Phase 1 | Domain layer + enforced module dependency architecture test |
| 3 | 2 | §5 Phase 2 | Persistence layer + initial EF Core migration |
| 4 | 3 | §5 Phase 3 | Docker Compose app services, health endpoint, CI hardening baseline |
| 5 | 4 | Feature 1 | Riot API client & typed models (contract-tested, no live calls) |
| 6 | 5 | Feature 2 | Account linking (REQ-DATA-001) |
| 7 | 6 | Feature 3 | Rate limiter + match/timeline ingestion (REQ-DATA-002/003) |
| 8 | 7 | Feature 4 | Game State Reconstruction |
| 9 | 8 | Feature 5 | Player Knowledge Engine (REQ-KNOWLEDGE-001/002) |
| 10 | 9a | Feature 6 | Decision Engine, core decision types (REQ-DEC-001/002) + false-positive suite |
| 11 | 9b | Feature 6 note | Decision Engine, remaining decision types (constructed from 9a template) |
| 12 | 10 | Feature 7 | Error Engine & Strength Engine (REQ-ERROR-001, PLAN-STRENGTH-001) |
| 13 | 11 | Feature 8 | Pattern Engine (REQ-PATTERN-001) |
| 14 | 12 | Feature 9 | Prevention Engine & Root Cause Analysis (REQ-PREVENTION-001 + PLAN-ROOTCAUSE/PREVENTION-002) |
| 15 | 13 | Feature 10 | Champion Advisor (REQ-CHAMPION-001) |
| 16 | 14 | Feature 11 | API layer (REQ-API-001) |
| 17 | 15 | Feature 12 | AI Coach (REQ-AI-001) + real root-cause AI adapter |
| 18 | 16 | Feature 13 | Frontend: dashboard, match report, timeline, champions, training |
| 19 | 17 | Feature 14 | Desktop agent: replay deep-link (REQ-REPLAY-001) |
| 20 | 18 | §9.4 | Security hardening: real JWT auth, per-user rate limiting, secrets audit |
| 21 | 19 | §10.4 | Observability + CI/CD hardening: logging, health/readiness, quality gates |
| 22 | 20 | §12.2 | Documentation: README, API docs, architecture/setup/dev/deployment/troubleshooting guides |
| 23 | 21 | §14.3 | Final Integration & Audit — Senior Engineer / Release Engineer review |

---

## 8. Testing Roadmap

| Phase(s) | Tests introduced | Coverage expectation | Cadence |
|---|---|---|---|
| 0 | CI skeleton only, no real tests | N/A | Every push |
| 1 | Architecture (dependency-rule) test | 100% of the forbidden-edge rules from Spec §21.1 | Every push |
| 2 | Repository round-trip integration tests (Testcontainers) | Every repository method | Every push |
| 3 | Docker build + health-check validation | N/A (infra smoke test) | Every push |
| 4 | Riot API client contract tests | Every client method × {success, 429, 404, malformed} | Every push |
| 5 | Account linking unit + integration | Every business rule in Feature 2 | Every push |
| 6 | Rate limiter unit tests, ingestion contract + integration tests | Limiter math, idempotency, mid-batch-429 recovery | Every push |
| 7 | Game State fixture/golden-output tests | Establishes the golden-output pattern reused through Phase 13 | Every push (diff-review-gated) |
| 8 | Knowledge Engine fixture tests incl. Spec §13.3 worked example | Must reproduce the worked example exactly | Every push |
| 9 | Decision Engine fixture tests + **false-positive regression suite** | Suite is merge-blocking from this phase forward | Every push, no exceptions |
| 10 | Error/Strength fixture tests incl. taxonomy-separation test | Every taxonomy code has ≥1 fixture case | Every push |
| 11 | Pattern Engine integration test reproducing Spec §16 worked example | Exact numeric match required | Every push |
| 12 | Root Cause / Prevention tests reproducing Spec §17.1/§17.2 worked examples | Exact match required | Every push |
| 13 | Champion Advisor fixture tests incl. meta-strength/fit separation test | One example per bucket minimum | Every push |
| 14 | API integration tests, DTO confidence-field reflection test, OpenAPI snapshot test | Every endpoint, every DTO | Every push |
| 15 | AI Coach eval harness | Four MVP questions minimum, tracked over time | Every push (fast subset) + full eval nightly/weekly (slower, costs LLM tokens) |
| 16 | Frontend component tests + Playwright E2E | Key components + one full happy-path E2E | Every push (component) / nightly or pre-merge only (E2E, slower) |
| 17 | Desktop agent unit tests + documented manual E2E | Filename-parsing logic | Every push (unit) / manual (E2E) |
| 18 | Security-focused integration tests (auth, ownership, rate limit) | Every auth/authz path | Every push |
| 19 | Full pipeline smoke test, Docker build validation for all services | End-to-end smoke | Every push |
| 20 | Documentation link-check / example-command validation | Every documented command actually runs | Pre-merge |
| 21 | Full regression run: everything above, plus manual exploratory pass | 100% | Before declaring MVP done |

**Fast tests vs. full suite.** `dotnet test` on every push runs everything except the AI Coach's full (multi-example, LLM-token-costing) eval sweep and the Playwright E2E suite, which run on a pre-merge/nightly cadence to keep iteration fast — this distinction is introduced starting Phase 15/16 and formalized in Phase 19's CI hardening.

**Linters / static analysis / build / Docker build / E2E — when to run each:**
- `dotnet format --verify-no-changes` and the C# compiler's warnings-as-errors: every push (fast, seconds).
- `dotnet test` (unit + integration, excluding slow suites): every push.
- Frontend lint (`eslint`) + typecheck (`tsc --noEmit`): every push touching `frontend/`.
- Full Docker build for all services: every push (Phase 3 onward) — catches Dockerfile drift immediately rather than at deploy time.
- AI Coach full eval sweep: nightly + required before any PR touching `Clarity.AiCoach` is merged.
- Playwright E2E: required before any PR touching `frontend/` or `Clarity.Api` is merged; also nightly.
- Manual desktop-agent E2E: before any release that touches `desktop/`.

**Reasonable coverage target.** No arbitrary blanket percentage target (e.g. "80% coverage") is imposed — per the Spec's own quality bar, the requirement is that every deterministic classification rule in `Clarity.Analysis` has a specific, named test proving its correct behavior on a real or realistic fixture, and that the false-positive regression suite and the four worked-examples (Knowledge §13.3, Pattern §16, Root Cause §17.1, Prevention §17.2) reproduce exactly. A coverage percentage is a weak proxy for this; hitting the specific fixture/worked-example bar is the real target.

---

## 9. Security Roadmap

### 9.1 What applies (and what deliberately doesn't)

Per Project Spec §22 and this plan's principle of not adding unnecessary mechanisms: Clarity needs authentication, authorization/ownership-scoping, secrets management, input validation, per-user rate limiting, and safe logging. It does **not** need CSRF protection in the classic sense (the API is a pure JSON REST API consumed by a SPA using bearer tokens, not cookie-based session auth against which CSRF attacks apply — if the JWT storage decision in Phase 18 changes to httpOnly cookies, this must be revisited, and is flagged as a re-check item in Phase 18's prompt). It does not need a WAF or DDoS-mitigation layer at this scale (self-hosted, small user base) — noted as a future consideration only, not implemented.

### 9.2 Authentication

Implemented properly in **Phase 18** (placeholder header-based auth used from Phase 5 through Phase 17 for testability, explicitly flagged in every relevant prompt as temporary). Real implementation: ASP.NET Core Identity or a lightweight custom JWT issuer (per Spec Technology Decisions — **decision: lightweight custom JWT issuer, consistent with the developer's existing AuthCore project conventions**, avoiding the heavier ASP.NET Core Identity framework for a solo-developer app with simple auth needs), short-lived access tokens (15 min) + refresh tokens (7 days, rotated on use).

### 9.3 Authorization / ownership scoping

Every resource-scoped endpoint (matches, patterns, profile, training goals) verifies the authenticated player owns the requested resource — this logic is introduced incrementally in Phase 14 (using the placeholder auth) and hardened/re-verified in Phase 18 against the real JWT claims.

### 9.4 Claude Code Prompt — Phase 18 (Security Hardening)
```
PHASE 18 — SECURITY HARDENING

Context: Phases 0–17 are done — the full functional MVP (backend, AI
Coach, frontend, desktop agent) exists but uses a placeholder
X-Player-Id header for authentication throughout, explicitly flagged as
temporary in every prior phase's prompt. Before making changes, grep the
codebase for every use of that placeholder header to build a complete
list of what needs to be replaced. Run `dotnet build` and `dotnet test`
and the frontend's build/test to confirm a fully green baseline across
the whole stack.

Goal: replace the placeholder auth mechanism with real JWT-based
authentication and authorization exactly per Project Spec Section 22, and
close the remaining security gaps listed in this plan's Section 9.

Steps:
1. Implement a lightweight custom JWT issuer in src/Clarity.Api/Auth/
   (do not add the full ASP.NET Core Identity framework -- ISSUE
   short-lived access tokens (15 minute expiry) and longer-lived refresh
   tokens (7 day expiry, single-use/rotated on refresh), matching this
   developer's existing AuthCore project conventions if you can infer
   them from context, otherwise a standard, well-reviewed JWT pattern).
   Add a minimal player registration/login flow (email + password,
   hashed with a standard modern algorithm -- do not implement your own
   crypto, use a well-established .NET password hashing API).
2. Replace EVERY use of the placeholder X-Player-Id header (from your
   grep in the context step) with real JWT-based authentication: extract
   the player ID from the validated JWT's claims, never from a
   client-supplied header. Add [Authorize] attributes (or equivalent
   middleware-based enforcement) to every endpoint that requires it.
3. Re-verify ownership-scoping logic on every resource-scoped endpoint
   (matches, patterns, profile, training goals, accounts) now reads the
   player ID from the validated JWT claims, not a header, and add
   integration tests specifically proving that Player A cannot access
   Player B's matches/patterns/profile/accounts even with a valid JWT for
   a different player.
4. Add per-user API rate limiting using ASP.NET Core's built-in rate
   limiting middleware (introduced in .NET 7+), scoped per authenticated
   player ID, distinct from and in addition to the Riot-API-facing rate
   limiter from Phase 6 -- this protects Clarity's own API from abuse
   independent of Riot's limits.
5. Audit secrets handling end to end: confirm the Riot API key, the LLM
   provider API key, the JWT signing key, and the database connection
   string are all sourced from environment variables / Docker secrets,
   never hardcoded, never logged (grep all log output configuration and
   any exception-message construction for accidental secret inclusion),
   and never returned in any API response.
6. Review and confirm (or fix) input validation on every API endpoint
   (Phase 14) -- use data annotations or a validation library already
   idiomatic to ASP.NET Core (FluentValidation is acceptable to add here
   if you find the built-in model validation insufficient for the more
   complex request shapes -- this is a reasonable, minimal new dependency
   if genuinely needed, note it clearly if you add it).
7. Confirm CORS is configured correctly and restrictively (only the
   frontend's actual origin(s) allowed, not a wildcard) for the
   production-like docker-compose configuration.
8. Re-check the CSRF applicability note from this plan's Section 9.1: if
   you implement JWT storage as an httpOnly cookie in the frontend
   (rather than the Authorization header, which doesn't need CSRF
   protection), you MUST add CSRF protection; if you keep bearer-token-
   in-Authorization-header (the more common SPA pattern and the
   recommended default here), confirm and state explicitly in your
   summary that CSRF protection is correctly not needed for that pattern.
9. Update the frontend (Phase 16) to implement a real login flow and
   attach the JWT correctly to API requests, replacing its temporary
   hardcoded dev-mode player ID.

Testing:
- Integration tests for the full auth flow: register, login, access a
  protected resource, token expiry, refresh flow, invalid/expired token
  rejection.
- The cross-player ownership-scoping tests described in step 3 -- these
  are the most important tests in this phase.
- Rate-limiting integration tests confirming a user exceeding the
  per-user limit gets a 429 from Clarity's own API.
- A secrets-audit test/script confirming no known secret value appears in
  any log output or API response during a full test suite run.

Constraints:
- Do not weaken any existing functional test to make auth integration
  easier -- if a Phase 5-17 test used the placeholder header, update it
  to use a real (test-issued) JWT instead, don't delete or skip it.
- Do not introduce a third-party auth-as-a-service dependency (e.g.
  Auth0, Clerk) -- the Project Spec's architecture is self-hosted and a
  lightweight custom JWT issuer is the appropriate scale.

After implementing:
1. Run the full test suite across backend and frontend — everything must
   pass, with zero remaining references to the placeholder header
   anywhere in the codebase (confirm via grep and report the result).
2. Fix any errors before reporting completion.

Do not begin Phase 19 (observability/CI hardening) work in this session.

When finished, give me:
- Summary of all files created/modified.
- Confirmation of every validation step, including the placeholder-header
  grep showing zero remaining occurrences.
- Explicit confirmation of the CSRF applicability decision (step 8) and
  your reasoning.
- Any security consideration from Project Spec Section 22 you found
  ambiguous or think needs a follow-up decision from me.
```

---

## 10. Infrastructure & DevOps

### 10.1 Docker & Docker Compose

Established progressively (Phase 0 skeleton, Phase 3 real app containers) and finalized in Phase 19 with production-realistic configuration: named volumes for Postgres persistence, resource limits appropriate to the self-hosted Ubuntu server's actual capacity, restart policies (`unless-stopped`), and a clear separation between `docker-compose.yml` (base, works anywhere) and `docker-compose.override.yml` (local-dev-specific overrides, e.g. exposing extra ports or mounting source for hot-reload) plus a `docker-compose.prod.yml` overlay introduced in Phase 19 for production-specific settings (no dev port exposure, log-driver configuration, etc.).

### 10.2 Environment variables & per-environment configuration

`.env.example` is the single documented source of every required variable, kept in sync every phase that introduces a new one (Riot API key, LLM provider key, JWT signing key, database connection string, Redis connection string, log level, CORS allowed origins). Real values live only in an untracked `.env` locally and in Docker secrets / the server's own environment in production — never in any committed file. `docs/environment-variables.md` (Phase 20) documents every variable's purpose, required/optional status, and example (non-secret) value.

### 10.3 CI/CD (GitHub Actions)

Progressive hardening: Phase 0's minimal build+test skeleton → Phase 3 adds Docker build validation and Testcontainers support → Phase 19 adds: quality gates (build must pass, all fast tests must pass, `dotnet format` must be clean, frontend lint/typecheck must be clean — **all required, no merge without green CI**, enforced via GitHub branch protection rules configured once in Phase 19), a separate slower nightly workflow for the AI Coach full eval sweep and Playwright E2E suite, and a deploy step.

### 10.4 Claude Code Prompt — Phase 19 (Observability + CI/CD Hardening)
```
PHASE 19 — OBSERVABILITY & CI/CD HARDENING

Context: Phases 0–18 are done, including real JWT authentication. Before
making changes, inspect the current .github/workflows/ci.yml, the current
docker-compose.yml, and the current Program.cs of Clarity.Api and
Clarity.Worker to see what logging/health-check scaffolding already
exists from Phases 3 and prior. Run the full test suite across backend
and frontend to confirm a green baseline.

Goal: implement structured logging, metrics, real health/readiness
checks, and harden the CI/CD pipeline into a proper quality-gated system,
covering PLAN-OBS-001 and PLAN-CI-001.

Steps:
1. Add Serilog to Clarity.Api and Clarity.Worker, configured for
   structured JSON logging to stdout (appropriate for Docker log
   collection) with a console-friendly format for local development.
   Ensure request logging includes a correlation/trace ID per request,
   and audit that no log statement anywhere in the codebase (grep across
   all phases' code) logs a secret value, a full JWT, or a raw password
   -- fix any violation found.
2. Upgrade the Phase 3 liveness-only /health endpoint into a proper
   two-tier health check: /health (liveness, no dependencies checked,
   always fast) and /health/ready (readiness, checks database
   connectivity, Redis connectivity, and — a lightweight check, not a
   real API call — that the Riot API key and LLM provider key are
   present/non-empty in configuration). Use ASP.NET Core's built-in
   HealthChecks middleware (Microsoft.Extensions.Diagnostics.HealthChecks
   plus the Npgsql and Redis health check packages) rather than
   hand-rolling this.
3. Add basic metrics: request count/duration per endpoint, ingestion job
   success/failure counts, analysis pipeline stage durations, AI Coach
   eval pass/fail rates over time. Use .NET's built-in
   System.Diagnostics.Metrics API (no external metrics backend
   dependency required for this scale -- expose a /metrics endpoint in
   OpenMetrics/Prometheus text format using
   OpenTelemetry.Exporter.Prometheus.AspNetCore if a low-effort package
   exists for this in the current .NET ecosystem, otherwise a simple
   custom /metrics endpoint is acceptable; use your judgment and document
   your choice).
4. Update docker-compose.yml with production-realistic settings: named
   volumes for Postgres data persistence, restart policies
   (unless-stopped) for all services, and split into a base
   docker-compose.yml plus a docker-compose.override.yml (local dev
   conveniences) and a new docker-compose.prod.yml (production-specific:
   no unnecessary port exposure, appropriate log driver configuration).
5. Harden .github/workflows/ci.yml: require build + fast test suite +
   dotnet format check + frontend lint/typecheck + Docker build
   validation to all pass before merge is allowed (configure this as a
   required status check — document in your summary that I need to
   enable GitHub's branch protection rule referencing this workflow,
   since that setting lives in repository settings, not workflow YAML).
   Add a SEPARATE workflow file (e.g. nightly.yml) running on a schedule
   trigger (nightly) plus on-demand, covering the AI Coach's full eval
   sweep and the Playwright E2E suite -- these are excluded from the
   required-on-every-push workflow because they're slow and the eval
   sweep costs LLM API tokens.
6. Add a deploy step (can be a simple SSH-based docker compose pull +
   up -d against the self-hosted Ubuntu server, triggered manually via
   workflow_dispatch for now rather than fully automated on every merge
   to main, since this is a solo-developer project where manual deploy
   control is reasonable) and document the rollback procedure (redeploy
   the previous image tag / git commit) in docs/deployment-guide.md
   (create a placeholder now if Phase 20 hasn't run yet, full content
   comes in Phase 20).

Testing:
- Integration test confirming /health always returns 200 quickly even
  if the database is down (true liveness semantics).
- Integration test confirming /health/ready returns 503 when the
  database or Redis is unreachable (use the Testcontainers fixture,
  stopping the container mid-test) and 200 when everything is healthy.
- Confirm the CI workflow syntax is valid and, if possible in this
  environment, that a workflow dry-run / act-based local simulation
  succeeds; otherwise clearly note it needs first-push validation.

Constraints:
- Do not add a heavy observability stack (no self-hosted Prometheus/
  Grafana/ELK deployment) — the Project Spec's scale (self-hosted,
  single server, small user base) does not justify that operational
  overhead; structured logs to stdout plus a /metrics endpoint a future
  lightweight scraper could consume is sufficient for now.
- Do not fully automate production deployment on every push to main in
  this phase — manual trigger (workflow_dispatch) is the correct scope
  for a solo-developer project at this stage.

After implementing:
1. Run the full test suite (backend + frontend) and confirm green.
2. Bring up the full docker-compose stack and manually verify /health,
   /health/ready (in both healthy and degraded states, by stopping a
   dependency container), and /metrics all behave correctly.
3. Fix any errors before reporting completion.

Do not begin Phase 20 (documentation) or Phase 21 (final integration)
work in this session.

When finished, give me:
- Summary of all files created/modified.
- Confirmation of every validation step, including the degraded-state
  readiness check.
- Explicit instructions for the GitHub branch protection setting I need
  to enable manually.
- Your reasoning for the metrics-export approach you chose.
```

---

## 11. Observability

**What must be observable, and how to validate it works** (this section consolidates what Phase 19 implements into a reference checklist for ongoing operation, not new implementation work):

| Signal | Where | How to validate |
|---|---|---|
| Structured request logs | Serilog → stdout (Docker logs) | `docker compose logs api \| grep <correlation-id>` traces one request end to end |
| Ingestion job outcomes | Structured log events + Hangfire dashboard | Trigger an ingestion, confirm success/failure is logged with match counts |
| Analysis pipeline stage durations | Metrics (`/metrics`) | Run analysis on a fixture match, confirm each stage's duration metric increments |
| AI Coach eval pass/fail trend | Tracked eval-output artifact (Phase 15) | Compare two consecutive nightly eval runs, confirm the artifact shows both |
| Liveness | `GET /health` | Always 200 while the process is up, even mid-database-outage |
| Readiness | `GET /health/ready` | 503 during a simulated dependency outage, 200 when healthy |
| Error tracking | Structured error-level logs with correlation IDs; `ExceptionHandlingMiddleware` (Phase 14) ensures every unhandled exception is logged before being converted to a `ProblemDetails` response | Force a 500 in a test environment, confirm it's logged with full context and never leaks a stack trace to the API response body |
| Alerts | Out of MVP scope — no alerting system implemented; documented as a `docs/troubleshooting.md` (Phase 20) manual-check procedure instead, appropriate for a single-operator self-hosted deployment | N/A for MVP |

---

## 12. Documentation

### 12.1 What to produce and maintain

- `README.md` (root) — project overview, quick start, link to all other docs.
- `docs/architecture.md` — the modular monolith structure, dependency rules, data flow (essentially a condensed, implementation-status-aware version of Project Spec §10–§12).
- `docs/setup-guide.md` — from-zero local development setup (clone, `.env` setup, `docker compose up`, run migrations, seed fixture data).
- `docs/development-guide.md` — coding conventions, testing conventions, how to add a new analysis rule, how to run the fixture/golden-output test workflow, Git strategy summary (linking to §13 below).
- `docs/environment-variables.md` — every variable, purpose, required/optional, example value.
- `docs/deployment-guide.md` — production deploy steps, rollback procedure.
- `docs/troubleshooting.md` — common failure modes and manual-check procedures (ties into §11's "no automated alerting" decision).
- API documentation — auto-generated from the Phase 14 OpenAPI spec, published/served at `/swagger`, linked from the README rather than hand-duplicated into a markdown file (avoids drift).

### 12.2 Claude Code Prompt — Phase 20 (Documentation)
```
PHASE 20 — DOCUMENTATION

Context: Phases 0–19 are done — the full MVP is implemented, tested,
secured, and observable. Before writing anything, inspect the entire
repository structure, re-read every placeholder doc file created in
Phase 0, and review the actual final shape of the API (via the OpenAPI
spec), the actual final environment variables in use (grep for
Environment.GetEnvironmentVariable / configuration binding across the
codebase and cross-reference against .env.example), and the actual
docker-compose files, so every document you write reflects the REAL,
current state of the system rather than the plan's original intentions
where those may have shifted during implementation.

Goal: produce complete, accurate documentation per Project Spec Section
43-equivalent needs and this plan's Section 12.1.

Steps:
1. Write the root README.md: project overview (what Clarity is, in a few
   paragraphs matching the Executive Summary tone from this plan's
   Section 1), quick start (clone, copy .env.example to .env, docker
   compose up), and a clear table of contents linking to every doc under
   docs/.
2. Write docs/architecture.md: the actual, as-built modular monolith
   structure (confirm it still matches Project Spec Section 10-12 — if
   anything genuinely diverged during implementation, document what was
   actually built and note the divergence explicitly rather than
   describing the original plan as if it were unchanged), the enforced
   dependency rules from Phase 1's architecture test, and a description
   of the analysis pipeline's actual stages as implemented across Phases
   7-13.
3. Write docs/setup-guide.md: precise, tested, step-by-step instructions
   from a completely fresh clone to a running local instance with fixture
   data loaded — actually follow your own instructions on a clean
   checkout (or as close to that as you can simulate) to confirm they
   work exactly as written, fixing any step that doesn't.
4. Write docs/development-guide.md: coding conventions actually used
   (confirm against .editorconfig and the actual codebase style), the
   fixture/golden-output testing workflow established in Phase 7 and used
   through Phase 13 (how to add a new fixture, how to intentionally
   update a golden file when a rule legitimately changes vs. when a diff
   indicates a real regression), and a summary of the Git strategy from
   this plan's Section 13.
5. Write docs/environment-variables.md: every environment variable
   actually read by the application (cross-reference your grep from the
   context step against .env.example, fix any mismatch you find in either
   direction), its purpose, whether required or optional, and an example
   non-secret value.
6. Write docs/deployment-guide.md: the actual production deployment
   procedure (docker-compose.prod.yml usage, the manual GitHub Actions
   workflow_dispatch deploy step from Phase 19) and rollback procedure.
7. Write docs/troubleshooting.md: common failure modes you'd expect
   (ingestion rate-limited, database migration failure, AI Coach eval
   regression, health check failures) each with a clear manual diagnostic
   procedure, consistent with this plan's Section 11 decision not to
   implement automated alerting for MVP.
8. Confirm the OpenAPI spec at /swagger is complete and accurate (spot
   check it against the actual controllers), and link to it clearly from
   the README rather than hand-duplicating endpoint documentation into a
   markdown file that could drift out of sync.

Testing / validation:
- For every command included in any doc (setup steps, deployment steps,
  troubleshooting diagnostic commands), actually run it and confirm it
  works exactly as documented — do not include an unverified command.
- Check that every environment variable documented actually exists in
  .env.example and vice versa (no undocumented variables, no documented-
  but-unused variables).

Constraints:
- Do not modify any application code in this phase — documentation only.
  If while writing documentation you discover an actual bug or
  inconsistency in the implementation, do NOT fix it yourself in this
  session; note it clearly in your final summary as something for Phase
  21's audit to formally catch, so it goes through the proper review
  rather than an undocumented docs-session fix.
- Do not write speculative documentation for features that don't exist
  yet (e.g. do not document duo-queue analysis as if it were implemented
  — it's explicitly out of scope per PLAN-DUO-001).

After completing:
1. Confirm every command in every doc was actually executed and worked.
2. Confirm the environment-variable cross-check (step 5 above) found no
   mismatches, or list exactly what mismatches you found and fixed (in
   the documentation, not the code).
3. Run the full test suite one more time to confirm nothing was
   accidentally broken (you shouldn't have touched code, but verify).

Do not begin Phase 21 (final integration/audit) work in this session —
that is a distinct, dedicated review pass.

When finished, give me:
- The full list of documentation files written/updated.
- Confirmation every documented command was actually verified.
- The list of any implementation issues you discovered while documenting
  (per the constraint above, un-fixed, flagged for Phase 21).
```

---

## 13. Git Strategy

### 13.1 Commit format

**Conventional Commits**, scoped by module: `feat(analysis): implement decision point detection for gank/invade/objective/recall/reset`, `fix(ingestion): correct token bucket refill timing under sustained load`, `test(analysis): add false-positive regression suite for decision quality`, `chore(ci): add Docker build validation step`, `docs(setup): document fresh-clone setup procedure`.

### 13.2 When to commit

- At the end of each logically-complete step within a phase's prompt (a phase typically yields 3–12 commits, never one giant commit covering the whole phase).
- Every commit that adds/changes classification logic in `Clarity.Analysis` includes its test(s) in the same commit.
- Migrations are committed together with the entity/configuration change that produced them, never separately.

### 13.3 Branching

- `main` is always green (protected, per Phase 19's branch-protection instruction) and always deployable.
- One feature branch per **Phase** (not per commit): `phase/09a-decision-engine-core`, `phase/14-api-layer`, etc. — matches how this plan's prompts are scoped, so a branch's diff corresponds exactly to one prompt's execution.
- For solo development, PRs from phase branches into `main` are optional formality (no second reviewer exists), but are still recommended even for a solo developer because they give a clean diff boundary to review before merging, and because the required-status-checks from Phase 19 apply to PRs.

### 13.4 When to merge

Only after a phase's full Exit Criteria (stated in that phase's section above) are met and CI is green on the phase branch. Never merge a phase branch with a known-failing false-positive regression test, a known-failing worked-example fixture test, or a known architecture-test violation — these three categories are the plan's explicit "never merge red" list, called out because they are the load-bearing correctness guarantees of the whole product, not because every other test category is unimportant.

---

## 14. Final Integration Phase (Phase 21)

### 14.1 What & why

A dedicated phase where nothing new is built — the entire system is audited end-to-end by an agent explicitly instructed to behave as a Senior Software Engineer / Release Engineer, not as a feature-implementation agent. This catches the class of issue that only shows up when everything is examined together: integration gaps between phases built in separate sessions, stale TODOs, incomplete error handling that individual phase reviews missed, documentation drift, and anything flagged-but-deferred by earlier phases (e.g. Phase 20's discovered-but-not-fixed issues list).

### 14.2 What it must include
- Full test suite execution (fast + slow/nightly suites, all of them, not just the fast default).
- Full build (backend + frontend) from a clean checkout.
- Full E2E suite (Playwright) and the AI Coach's full eval sweep.
- Integration validation: manually exercise the complete pipeline against a real (or realistically fixture-seeded) linked account — link account → ingest → reconstruct → knowledge → decide → classify → pattern → prevent → recommend → view in frontend → ask the AI Coach a question — end to end, once, by hand, in addition to the automated tests.
- Security validation: re-run the Phase 18 auth/ownership tests, confirm the secrets audit still finds nothing, confirm CORS/rate-limiting are correctly configured in the production-like compose file.
- Performance validation: a rough check against Project Spec §26's stated envelopes (20/50/100 matches per player; per-match analysis completing in low single-digit seconds) — not a full load-testing exercise, but a sanity check that nothing regressed to minutes-per-match.
- Architecture review: re-run the Phase 1 architecture test explicitly and additionally manually skim each module's actual dependencies to confirm the automated test isn't missing an edge case the test itself doesn't cover.
- Code review pass: search for leftover `TODO`/`FIXME`/`HACK` comments across the whole codebase; each must be either resolved now (if trivial) or explicitly logged as a tracked, intentional post-MVP item (never silently left ambiguous).
- Documentation review: confirm Phase 20's documentation still matches reality after Phase 21's own fixes (if Phase 21 fixes anything that changes documented behavior, the docs must be updated in the same phase, not left stale).
- UX review: walk through every frontend page (dashboard, match report, timeline, champions, training) and confirm it matches the Spec §3/§41 brand direction and doesn't have any broken/empty-state rendering.
- Cleanup: dead code, unused dependencies, commented-out code blocks — removed.
- Detect incomplete functionality: cross-check the [Requirement Coverage Matrix](#3-requirement-coverage-matrix) against actual implementation, updating every row's Status column truthfully (this is the one place in the whole document where `Status` is meant to be actually filled in, since Phase 21 is literally the audit of completeness).

### 14.3 Claude Code Prompt — Phase 21 (Final Integration & Audit)
```
PHASE 21 — FINAL INTEGRATION & AUDIT

Context: Phases 0–20 are complete — every feature, security hardening
pass, observability implementation, and documentation set described in
the Master Implementation Plan has been built. This is NOT a feature-
implementation session. Act as a Senior Software Engineer / Release
Engineer performing a pre-production release audit of a codebase you did
not personally write, with no assumption that everything is correct just
because each phase individually reported success.

Before doing anything else, read the entire Master Implementation Plan
document end to end (particularly Section 3, the Requirement Coverage
Matrix, and Section 15, the Definition of Done) and the entire current
repository structure, so you have full context on what SHOULD exist
before checking what DOES exist.

Your task, in order:

1. FULL TEST EXECUTION. Run the complete test suite — every backend test
   project, the frontend test suite, the AI Coach's full eval sweep (not
   just the fast subset), and the Playwright E2E suite. Report exact
   pass/fail counts for each. If anything fails, fix it — but see
   constraint 4 below on scope of fixes.

2. FULL BUILD VALIDATION. From what should be treated as a clean
   checkout (a fresh `dotnet build` and `npm run build` with no stale
   artifacts), confirm both backend and frontend build cleanly, and that
   `docker compose build` succeeds for every service.

3. END-TO-END PIPELINE WALKTHROUGH. Using a real or fixture-seeded
   account, manually exercise the ENTIRE pipeline once, end to end:
   link an account, trigger ingestion, confirm matches and timelines are
   persisted, confirm game state reconstruction runs, confirm player
   knowledge states are computed, confirm decision points are detected
   and scored, confirm errors and strengths are classified, confirm
   patterns are computed (seed enough matches if needed to clear the
   minimum-sample threshold), confirm at least one prevention rule and
   root cause are generated, confirm champion recommendations are
   produced, view the results in the frontend dashboard and a match
   report page, and ask the AI Coach at least one of the four MVP
   questions and confirm a well-formed, citation-backed answer. Document
   exactly what you did and what you observed at each step — this is a
   manual validation, not something you can shortcut by only reading the
   code.

4. SECURITY VALIDATION. Re-run the Phase 18 auth/ownership tests
   explicitly and confirm they still pass. Re-run the secrets audit
   (grep for hardcoded secrets, secrets in logs, secrets in API
   responses) across the ENTIRE codebase, not just Phase 18's original
   scope, since later phases (19, 20) may have introduced new logging
   statements. Confirm CORS and rate-limiting configuration in the
   production docker-compose overlay.

5. PERFORMANCE SANITY CHECK. Time a full analysis pipeline run (ingest
   through classification) for a single match and confirm it completes
   in low single digits of seconds, consistent with Project Spec Section
   26's stated expectation — this is a sanity check, not a full load
   test; if it's dramatically slower, investigate why before reporting
   completion, but do not attempt a full performance-optimization
   project in this phase if the issue is non-trivial — instead, document
   it clearly as a known issue requiring focused follow-up.

6. ARCHITECTURE REVIEW. Explicitly re-run the Phase 1 architecture test
   and confirm it passes. Additionally, manually inspect each src/
   project's actual project references and compare against the Project
   Spec Section 21.1 dependency table — confirm there is no violation the
   automated test's specific checks might not cover (e.g. a reference
   that's technically allowed by the automated check's specific assertion
   logic but violates the spirit of the boundary).

7. CODE CLEANUP AUDIT. Search the entire codebase for TODO, FIXME, HACK,
   and similar markers. For each one found: if it's trivial to resolve
   correctly right now, resolve it (and note what you did). If it
   represents a genuine, deliberate, larger deferred decision (e.g. the
   champion-ultimate-cooldown-tracking limitation from Phase 8, or the
   curated-champion-subset scope limit from Phase 13), leave it, but
   compile a complete, explicit list of every such deliberately-deferred
   item in your final report — nothing should remain ambiguous about
   whether an incomplete-looking piece of code is "known and accepted" vs
   "accidentally forgotten."

8. DOCUMENTATION ACCURACY RE-CHECK. If step 1-7 caused you to fix
   anything that changes actual system behavior described in Phase 20's
   documentation, update that documentation in this same session so docs
   and code never diverge as a result of this audit.

9. UX WALKTHROUGH. Visit every frontend page (dashboard, a match report
   with its timeline, the champions page, the training page) against a
   running stack with real/fixture data and confirm each renders
   correctly, matches the navy/blue/white minimalist brand direction from
   Project Spec Section 3/41, and has no broken empty-state or error-state
   rendering. Note anything visually inconsistent with the brand
   direction, but do not undertake a full redesign in this phase — flag
   polish-level issues as follow-ups, only fix functionally broken
   rendering.

10. REQUIREMENT COVERAGE AUDIT. Go through the Master Implementation
    Plan's Section 3 (Requirement Coverage Matrix) row by row. For each
    requirement ID, verify — by pointing to the actual specific
    file/test, not by assuming a phase "must have" implemented it —
    whether it is genuinely Done, still In Progress, or was somehow
    missed entirely. Produce an updated version of that table with every
    Status column filled in truthfully based on your actual verification,
    and call out prominently (do not bury in a table) ANY requirement you
    find is NOT actually Done — this is the single most important output
    of this entire phase, since the whole point of Section 3 was to make
    incomplete coverage impossible to hide.

Constraints:
- This phase may touch any file in the repository if a genuine bug fix is
  required, but the SCOPE of any fix must be the minimum necessary to
  correctly resolve the specific issue found — do not use this phase to
  refactor, redesign, or add new features. If you find something that
  seems to need a larger change than a minimum-scope fix, do NOT make
  that larger change; document it clearly as a required follow-up instead
  and explain why you did not attempt it in this session.
- Do not mark any requirement as Done in the coverage table without
  pointing to the specific evidence (file, test name, or manual
  walkthrough observation) that justifies it.
- Do not silently skip any of the 10 steps above, even if you believe a
  step is unnecessary — if you genuinely believe a step doesn't apply,
  state why explicitly rather than omitting it from your report.

After completing all 10 steps:
1. Provide the full updated Requirement Coverage Matrix with real Status
   values.
2. Provide the complete list of deliberately-deferred/known-limitation
   items discovered in step 7.
3. Provide the complete list of any genuinely incomplete or broken
   functionality discovered anywhere in steps 1-9, clearly separated from
   the deliberately-deferred list — these are different categories and
   must not be conflated.
4. State explicitly, based on all of the above: is Clarity's MVP,
   as defined in Project Spec Section 27 and this plan's Section 15
   (Definition of Done), actually complete? Answer with your honest
   engineering judgment, not an optimistic assumption — if the answer is
   no, list exactly what remains.
```

---

## 15. Definition of Done

This is a working checklist. Nothing below is pre-checked; use it during and after Phase 21 to make an honest completion determination.

**Functional completeness**
- [ ] Every `REQ-*` and `PLAN-*` row in the [Requirement Coverage Matrix](#3-requirement-coverage-matrix) is `Done`, each backed by a specific, named, passing test (not an assumption).
- [ ] `PLAN-DUO-001` (duo-queue) is confirmed absent/stubbed-only, per its explicit out-of-MVP-scope status — not accidentally implemented, not accidentally forgotten as a stub either.
- [ ] The end-to-end pipeline (link → ingest → reconstruct → knowledge → decide → classify → pattern → prevent → recommend → explain) runs successfully against a real or realistic linked account, per Project Spec §27 point 10.
- [ ] All ten points of Project Spec §27's MVP Definition are independently verifiable and verified.

**Testing**
- [ ] Full test suite (fast + slow) passes.
- [ ] The false-positive regression suite passes, including both canonical cases (good-decision-bad-outcome, bad-decision-good-outcome).
- [ ] All four worked-examples reproduce exactly (Knowledge §13.3, Pattern §16, Root Cause §17.1, Prevention §17.2).
- [ ] AI Coach eval harness passes for all four MVP-required questions.
- [ ] Playwright E2E happy-path test passes.
- [ ] Architecture (dependency-rule) test passes, and was manually spot-checked beyond just the automated assertion.

**Build & CI**
- [ ] Backend builds cleanly from a fresh checkout.
- [ ] Frontend builds cleanly from a fresh checkout.
- [ ] All Docker images build successfully.
- [ ] CI pipeline is green, with required status checks enforced via branch protection.
- [ ] `dotnet format --verify-no-changes` and frontend lint/typecheck both pass.

**Security**
- [ ] Real JWT authentication is in place; zero remaining references to the Phase 5–17 placeholder header mechanism anywhere in the codebase.
- [ ] Cross-player ownership-scoping is verified by tests for every resource-scoped endpoint.
- [ ] Per-user API rate limiting is active.
- [ ] Secrets audit finds zero hardcoded secrets, zero secrets in logs, zero secrets in API responses.
- [ ] CORS is configured restrictively for the production configuration.
- [ ] The CSRF-applicability decision (bearer-token-in-header vs. cookie storage) is explicitly documented and consistent with what was actually implemented.

**Documentation**
- [ ] README, architecture, setup, development, environment-variables, deployment, and troubleshooting docs all exist, are accurate as of the final Phase 21 state (not stale from an earlier phase), and every documented command has been actually verified to work.
- [ ] OpenAPI spec is accurate and accessible.

**Observability**
- [ ] Structured logging is in place with no secret leakage.
- [ ] `/health` and `/health/ready` both behave correctly, including under simulated dependency outage.
- [ ] Basic metrics are exposed and were manually confirmed to increment during a real pipeline run.

**Production readiness**
- [ ] `docker-compose.prod.yml` exists and reflects production-appropriate settings (no dev port exposure, restart policies, named volumes).
- [ ] A documented, tested manual deploy procedure exists (`docs/deployment-guide.md`), including rollback.
- [ ] Performance sanity check (§14.2) confirms per-match analysis completes in low single-digit seconds, matching Project Spec §26.

**No critical functionality pending**
- [ ] Every `TODO`/`FIXME`/`HACK` in the codebase is either resolved or explicitly catalogued as a deliberate, documented, non-blocking limitation (Phase 21 step 7's output).
- [ ] The Phase 21 audit's final honest judgment call ("is Clarity's MVP actually complete?") is a documented **yes**, not an unresolved "mostly."

---

## 16. Master Execution Order

| # | Phase | Objective | Dependencies | Prompt | Expected Result | Approval Criterion | Next Phase |
|---|---|---|---|---|---|---|---|
| 0 | Repository Bootstrap | Structure, tooling, CI skeleton | None | §4.9 | Empty-but-real solution builds, CI green | §4.8 exit criteria all checked | 1 |
| 1 | Domain Layer & Architecture Test | Domain entities + enforced module boundaries | 0 | §5 Phase 1 | All entities compile; architecture test proven to catch violations | Architecture test passes and was verified to actually fail on a forbidden reference | 2 |
| 2 | Persistence Layer | EF Core schema + first migration | 1 | §5 Phase 2 | Full Spec §12 schema exists; repo round-trip tests pass | Migration applies cleanly; integration tests green | 3 |
| 3 | Infra & CI Baseline | Real app containers, health endpoint, CI w/ Testcontainers | 2 | §5 Phase 3 | `docker compose up` brings up 4 healthy services | Health check 200; CI green including integration tests | 4 |
| 4 | Riot API Client | Typed, contract-tested Riot client | 3 | Feature 1 | All 6 client methods contract-tested | Success/429/404/malformed paths all covered | 5 |
| 5 | Account Linking | REQ-DATA-001 | 4 | Feature 2 | Idempotent, ownership-safe account linking | 4 acceptance criteria in Feature 2 met | 6 |
| 6 | Rate Limiter & Ingestion | REQ-DATA-002/003 | 5 | Feature 3 | Idempotent, rate-limit-safe match/timeline ingestion | 4 acceptance criteria in Feature 3 met | 7 |
| 7 | Game State Reconstruction | Chronological, typed timeline | 6 | Feature 4 | Golden-output pattern established | 4 acceptance criteria in Feature 4 met | 8 |
| 8 | Player Knowledge Engine | REQ-KNOWLEDGE-001/002 | 7 | Feature 5 | Spec §13.3 worked example reproduces exactly | 4 acceptance criteria in Feature 5 met, worked example passing | 9a |
| 9a | Decision Engine (core types) | REQ-DEC-001/002, false-positive suite | 8 | Feature 6 | 5 core decision types scored on 3 levels | False-positive suite passes, both canonical cases | 9b |
| 9b | Decision Engine (remaining types) | Full REQ-DEC-001 coverage | 9a | Feature 6 note | 7 remaining decision types scored | Same false-positive suite still green with expanded coverage | 10 |
| 10 | Error & Strength Engines | REQ-ERROR-001, PLAN-STRENGTH-001 | 9b | Feature 7 | Full taxonomy coverage, mechanical/decision separation proven | 3 acceptance criteria in Feature 7 met | 11 |
| 11 | Pattern Engine | REQ-PATTERN-001 | 10 | Feature 8 | Spec §16 worked example reproduces exactly | 3 acceptance criteria in Feature 8 met | 12 |
| 12 | Prevention & Root Cause | REQ-PREVENTION-001, PLAN-ROOTCAUSE/PREVENTION-002 | 11 | Feature 9 | Spec §17.1/§17.2 worked examples reproduce exactly | 3 acceptance criteria in Feature 9 met | 13 |
| 13 | Champion Advisor | REQ-CHAMPION-001 | 9b, 6 | Feature 10 | 4-bucket recommendations, meta/fit separation proven | 3 acceptance criteria in Feature 10 met | 14 |
| 14 | API Layer | REQ-API-001 | 5–13 | Feature 11 | Full Spec §20 endpoint table implemented | 3 acceptance criteria in Feature 11 met | 15 |
| 15 | AI Coach | REQ-AI-001 | 14, 12 | Feature 12 | 4 MVP questions pass eval harness | 3 acceptance criteria in Feature 12 met | 16 |
| 16 | Frontend | REQ-UI-001 + dashboard/champion/training UI | 14 | Feature 13 | Dashboard, match report, timeline, champions, training UIs live | 4 acceptance criteria in Feature 13 met, E2E passing | 17 |
| 17 | Desktop Agent | REQ-REPLAY-001 | 6, 16 | Feature 14 | Local replay detection + OS-level launch, no content parsing | 3 acceptance criteria in Feature 14 met | 18 |
| 18 | Security Hardening | Real JWT auth, ownership, rate limiting, secrets audit | 0–17 | §9.4 | Placeholder auth fully replaced | DoD Security section fully checked | 19 |
| 19 | Observability & CI/CD Hardening | Logging, health/readiness, metrics, quality-gated CI | 18 | §10.4 | Full observability stack + hardened CI | DoD Observability + Build&CI sections fully checked | 20 |
| 20 | Documentation | Full doc set, verified commands | 19 | §12.2 | Complete, accurate, verified documentation | DoD Documentation section fully checked | 21 |
| 21 | Final Integration & Audit | Whole-system audit, honest completion determination | 0–20 | §14.3 | Updated Requirement Coverage Matrix, honest yes/no on completion | Definition of Done (§15) fully checked, audit answer is "yes" | — (MVP complete) |

**This table is the single execution path for the entire project.** Work through it top to bottom; do not skip ahead; do not consider any phase's "Next Phase" column started until the current phase's "Approval Criterion" is genuinely met, verified by tests and (for Phase 21) explicit human review of the audit's honest judgment call.

