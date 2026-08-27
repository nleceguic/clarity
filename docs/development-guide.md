# Development Guide

## Coding conventions

Enforced by `.editorconfig` (root) plus `dotnet format --verify-no-changes` in CI — don't rely on
memory, run `dotnet format` before committing if you're ever unsure.

- **Indentation:** 4 spaces, CRLF line endings, UTF-8 **with BOM** for every `.cs` file (`.editorconfig`'s
  `[*.cs] charset = utf-8-bom` — if you create a new `.cs` file with a tool that doesn't add a BOM,
  `dotnet format` will fix it, but `dotnet format --verify-no-changes` will fail CI until you run it).
- **`var`:** preferred for built-in types and when the type is apparent from the right-hand side;
  spelled out otherwise.
- **Namespaces:** file-scoped (`namespace Clarity.Api.Controllers;`, not the block-brace form).
- **Braces:** always used, opening brace on its own new line (Allman style).
- **`this.`:** never used for field/property/method access.
- **Nullable reference types:** enabled solution-wide (`Directory.Build.props`), along with
  `TreatWarningsAsErrors` — a nullability warning is a build failure, not a suggestion.
- **Comments:** the codebase's actual convention (visible throughout `src/`) is to explain *why*, not
  *what* — a comment exists to record a non-obvious constraint, a deliberate scope decision, or the
  reasoning behind an implementation choice a reader couldn't derive from the code itself. Comments
  restating what a line obviously does don't appear in this codebase; don't add them.
- **Records vs. classes:** immutable domain concepts (value objects, most `Clarity.Domain` entities
  without ingestion-driven mutation) are records; entities updated in place after creation are
  classes with settable properties.

## Testing conventions

Every `src/` project has a matching `tests/` project. Two test *kinds* exist side by side and serve
different purposes:

- **Ordinary unit/integration tests** (`Clarity.Analysis.Tests`, `Clarity.Domain.Tests`,
  `Clarity.Ingestion.Tests`, `Clarity.AiCoach.Tests`, `Clarity.ChampionAdvisor.Tests`,
  `Clarity.Api.IntegrationTests`) — standard xUnit `[Fact]`/`[Theory]` assertions. The integration
  tests project runs against a real Postgres via Testcontainers (`PostgresFixture`) rather than an
  in-memory provider, so indexes/constraints/JSONB columns are exercised for real.
- **Fixture/golden-output tests** (`Clarity.Analysis.FixtureTests`) — see below; a different pattern
  specifically for the analysis engines, established in Phase 7 and used through Phase 13.

### The fixture/golden-output workflow

Each analysis engine that transforms match data (`GameStateReconstructor`, the Decision Engine, the
Error/Strength Engines, the Player Knowledge Engine's "worked example") has its own
`tests/Clarity.Analysis.FixtureTests/<Engine>/` folder with three parts:

```
<Engine>/
  Fixtures/           raw input — real (or realistic) Riot match.json + timeline.json
  Golden/              a committed JSON file: the engine's VERIFIED CORRECT output for that input
  <Engine>GoldenTests.cs   loads both, runs the real engine, asserts deep-equality
```

A golden file is not test input — it's a captured, hand-verified output. The test doesn't assert
specific fields one at a time; it pins the *entire* output shape, so it catches things a
field-by-field assertion would miss (a value silently disappearing, an unrelated field shifting).

**Adding a new fixture/golden test for a new engine or scenario:**

1. Add a realistic `match.json`/`timeline.json` under a new `Fixtures/` folder (real Riot API
   response shape — copy the structure from an existing fixture and adjust the specific values the
   new scenario needs).
2. Write the test to call the real engine against that fixture and serialize its output.
3. Run the test once expecting failure (no golden file exists yet) — the failure message includes the
   actual output.
4. **Hand-verify** every value in that output against the raw fixture JSON — champion identity per
   participant, per-frame gold/xp/level/position against the raw Timeline JSON, every event's fields
   against the raw event that produced it. This step is a manual judgment call; nothing in the test
   suite can make it for you.
5. Save the verified output as the new `Golden/*.golden.json` file.
6. Re-run — it should now pass.

**Updating an existing golden file — the critical distinction:**

- **A diff appears and the engine change was intentional and correct** (a reconstruction/scoring/
  classification rule legitimately changed): re-verify the new output by hand the same way as above,
  overwrite the golden file, and get that diff specifically reviewed before merging — a golden-file
  change is a behavior change to every downstream analysis engine, and deserves the same scrutiny as
  a schema migration.
- **A diff appears and you didn't intend to change that engine's behavior**: that's a real
  regression. Fix the code, not the golden file.
- **Never hand-edit a golden file to make a failing test pass.** There is no third option between
  "regenerate it because the change is verified-correct" and "fix the code because it's a real bug."

See `tests/Clarity.Analysis.FixtureTests/GameState/README.md` for the original, most detailed
worked-through example of this process.

## Adding a new analysis rule

For a new Decision Engine detector, Error/Strength classifier, or Root Cause rule: add the detector/
classifier class under the relevant `Clarity.Analysis/<Area>/` folder, wire it into the orchestrating
type (`AnalysisPipelineOrchestrator` in `Clarity.Worker` for pipeline wiring), add unit tests in
`Clarity.Analysis.Tests`, and add or extend a golden-output fixture test if the rule changes an
engine's overall output shape. Never add a rule that could reference `Clarity.Persistence`,
`Clarity.Api`, or `Clarity.AiCoach` directly — the architecture test in
`Clarity.Analysis.Tests/Architecture/DependencyRulesTests.cs` will fail the build if you do (see
`docs/architecture.md`).

## Git strategy

- **Commit format:** [Conventional Commits](https://www.conventionalcommits.org/), scoped by module —
  `feat(analysis): implement decision point detection for gank/invade/objective/recall/reset`,
  `fix(ingestion): correct token bucket refill timing under sustained load`,
  `test(analysis): add false-positive regression suite for decision quality`,
  `chore(ci): add Docker build validation step`, `docs(setup): document fresh-clone setup procedure`.
- **When to commit:** at the end of each logically-complete step, not one giant commit per phase/
  feature. A commit that adds/changes classification logic in `Clarity.Analysis` includes its test(s)
  in the same commit. Migrations are committed together with the entity/configuration change that
  produced them, never separately.
- **Branching:** `main` is always green and deployable (protected via required status checks — see
  `docs/deployment-guide.md` and the CI workflow). Feature branches are scoped one-per-phase/feature,
  not one-per-commit, so a branch's diff corresponds to one coherent unit of work.
- **When to merge:** only once the full test suite is green and `dotnet format --verify-no-changes`
  passes. Never merge with a known-failing false-positive regression test, a known-failing
  golden-output fixture test, or a known architecture-test violation — these three are the
  load-bearing correctness guarantees of the whole product.

## Running the test suite locally

```bash
dotnet test                                                          # everything except the AI eval sweep
dotnet test --filter "FullyQualifiedName!~Clarity.AiCoach.Evals"     # matches CI's required workflow exactly
dotnet test tests/Clarity.AiCoach.Evals                              # the slow, LLM-token-costing golden-dataset sweep (nightly only)
cd frontend && npm run lint && npx tsc --noEmit && npm test && npm run build
```
