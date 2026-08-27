# Phase 19 — Observability & CI/CD Hardening Implementation Plan

> Executed inline (same session, same approach as Phase 18) — not handed to subagents. This plan is a working reference, not a subagent dispatch document, so tasks are scoped at implementation-file granularity rather than 2-5-minute steps.

**Goal:** Structured logging (Serilog, JSON to stdout), real two-tier health checks, basic metrics (`System.Diagnostics.Metrics` + Prometheus text-format `/metrics`), a hardened required-on-every-push CI workflow, a separate nightly workflow for slow/costly suites, a manual-dispatch deploy workflow, and a production-realistic docker-compose split.

## Pre-flight findings (already fixed, prerequisite to everything below)

1. `dotnet format --verify-no-changes` — already required in `ci.yml` — was failing on every file Phase 18 added (missing the `.editorconfig`-mandated UTF-8 BOM, since the Write tool doesn't add one). Fixed via `dotnet format` + commit `f4a4162`.
2. Confirmed baseline: 371/378 backend tests pass; the 6 failures are the same ones already diagnosed as pre-existing on `main` before Phase 18 (5 account-linking/match-ingestion test-isolation bugs sharing a hardcoded PUUID across independent tests with no per-test DB reset, 1 AI eval assertion). Frontend: build/lint/test all green (one pre-existing unrelated lint warning in `ReplayButton.tsx`).
3. **Decision, in scope for this phase:** fix the 5 test-isolation failures now (Task 0 below). Rationale: Phase 19's entire point is making "all tests pass" a hard merge gate — shipping that gate already-red defeats the phase's purpose, and the fix is the same mechanical pattern already applied elsewhere (unique PUUID/match-ID per test invocation instead of a shared constant). The AI eval failure moves to `nightly.yml` regardless (matches the master plan's own stated design) and is left as-is — a golden-dataset content assertion, unrelated to CI/observability.

## Design decisions

- **Metrics export:** `System.Diagnostics.Metrics` (`Meter`/`Counter<T>`/`Histogram<T>`) for instrumentation — matches the prompt's default. For export, `OpenTelemetry.Exporter.Prometheus.AspNetCore` (`AddOpenTelemetry().WithMetrics(...).AddPrometheusExporter()` + `app.MapPrometheusScrapingEndpoint("/metrics")`) — this is the "low-effort package" the prompt anticipated finding, and it's genuinely low-effort: no collector, no external service, just an in-process text endpoint a future lightweight scraper (or `curl`) can read. Also wires in ASP.NET Core's own built-in meters (`Microsoft.AspNetCore.Hosting`, `Microsoft.AspNetCore.Server.Kestrel`, `System.Net.Http`) for request count/duration per route "for free" rather than hand-rolling that.
- **Worker gets an HTTP surface it didn't have before.** `Clarity.Worker` is currently a pure `Host.CreateApplicationBuilder` console host (base image `dotnet/runtime`, no Kestrel) — it cannot serve `/metrics` as-is, and ingestion/analysis (the two pipelines the prompt explicitly wants metered) run *in the Worker*, not the Api. Converting it to `Microsoft.NET.Sdk.Web` + `WebApplication.CreateBuilder` is a small, low-risk change (Hangfire's DI wiring is identical either way; `Hangfire.AspNetCore` is already referenced) and is the only way to make Worker's own metrics scrapable. Worker gets `/metrics` and a liveness-only `/health` (no `/health/ready` — Worker serves no user-facing requests, so a DB-down state is already visible as failed job logs/metrics, not something a load balancer needs to route around). Not published to the host by default (internal Docker network only) — see docker-compose split below.
- **Health checks:** `AspNetCore.HealthChecks.NpgSql` + `AspNetCore.HealthChecks.Redis` (the Xabaril community collection — exactly "the Npgsql and Redis health check packages" the prompt names) plus one hand-written `IHealthCheck` for API-key presence. `/health` uses `Predicate = _ => false` (skips every registered check — true liveness, can never be dragged down by a dependency). `/health/ready` filters to checks tagged `"ready"`.
- **Degraded-state tests:** a dedicated, non-shared Postgres Testcontainer that the test itself stops mid-test (the literal "stopping the container mid-test" the prompt asks for) — never the shared `PostgresFixture` every other test depends on. Redis's degraded case uses a deliberately-unreachable connection string (simpler than adding a new `Testcontainers.Redis` dependency for the same observable behavior).
- **CI workflow syntax:** no `actionlint`/`act` available in this environment — validated by careful manual review + a plain YAML parse (`python -c "import yaml; yaml.safe_load(...)"` or equivalent) to catch structural errors. Explicitly flagged as needing first-push validation, per the prompt's own fallback instruction.

---

### Task 0: Fix the 5 pre-existing test-isolation failures

**Files:** `tests/Clarity.Api.IntegrationTests/Controllers/AccountsControllerTests.cs`, `tests/Clarity.Api.IntegrationTests/MatchIngestion/MatchIngestionJobIntegrationTests.cs`

Root causes (confirmed by reading both files):
- `AccountsControllerTests`: `private const string Puuid = "integration-test-puuid";` is a fixed value returned by every test's Riot-API stub responder; every test that successfully links an account persists an `Account` row with that same PUUID, and the unique index on `accounts.puuid` means the second test (in whatever order xUnit happens to run them) to attempt a fresh link collides with the first.
- `MatchIngestionJobIntegrationTests`: same pattern for the seeded `Account.Puuid` (`"integration-ingestion-puuid"`, shared by both tests in the file) **and** a shared `MatchIds` array (`NA1_5000000001..03`), plus `IngestRecentMatchesAsync_SeededAccount_InsertsExactRowCount_AndIsIdempotentOnRerun` asserts `dbContext.Matches.CountAsync()` **unscoped** — a global table count polluted by every other test in the shared Postgres container that has ever inserted a match.

Fix: make the PUUID and match IDs unique per test invocation (`Guid.NewGuid()`-based), and scope the row-count assertion to this test's own match IDs instead of a global count.

- [x] `AccountsControllerTests.cs`: change `RiotSuccessResponder` from a bare static method to `private static Func<HttpRequestMessage, HttpResponseMessage> RiotSuccessResponder(string puuid) => request => { ... };`, generate `var puuid = $"integration-test-{Guid.NewGuid()}";` in each test that calls it, update the one assertion that referenced the old `Puuid` constant.
- [x] `MatchIngestionJobIntegrationTests.cs`: replace the shared `Puuid` const and `MatchIds` static array with per-test-generated values threaded through `SeedAccountAsync`/`StandardResponder`; change the row-count assertion to `dbContext.Matches.CountAsync(m => matchIds.Contains(m.RiotMatchId))`.
- [x] Run both files' tests + the full `Clarity.Api.IntegrationTests` suite to confirm 80/80 (well — 79/80, the AiCoach eval is a different project; confirm zero failures in this project specifically) and no new flakiness.

---

### Task 1: Serilog structured logging (Api + Worker)

**Files:** `src/Clarity.Api/Clarity.Api.csproj`, `src/Clarity.Worker/Clarity.Worker.csproj`, both `Program.cs`.

- [x] Add `Serilog.AspNetCore` (pulls in `Serilog.Extensions.Hosting`, `Serilog.Settings.Configuration`, `Serilog.Sinks.Console`, `Serilog.Formatting.Compact`'s peers) — actually add explicitly: `Serilog.AspNetCore`, `Serilog.Formatting.Compact` (for `CompactJsonFormatter`, the standard single-line-JSON-per-event format, ideal for Docker log collection).
- [x] `Program.cs` (both), right after `builder = ...CreateBuilder(args)`:
  ```csharp
  builder.Host.UseSerilog((context, services, configuration) =>
  {
      configuration
          .ReadFrom.Configuration(context.Configuration)
          .ReadFrom.Services(services)
          .Enrich.FromLogContext();

      if (context.HostingEnvironment.IsDevelopment())
      {
          configuration.WriteTo.Console();
      }
      else
      {
          configuration.WriteTo.Console(new Serilog.Formatting.Compact.CompactJsonFormatter());
      }
  });
  ```
- [x] Api only: correlation ID middleware (first in the pipeline, before everything else) + `app.UseSerilogRequestLogging()`:
  ```csharp
  app.Use(async (context, next) =>
  {
      using (Serilog.Context.LogContext.PushProperty("TraceId", context.TraceIdentifier))
      {
          await next();
      }
  });
  app.UseSerilogRequestLogging();
  ```
  (`HttpContext.TraceIdentifier` is Kestrel's own per-request unique ID — no new correlation-ID-generation code needed, and it already appears in ASP.NET Core's default diagnostic `Activity` too.)
- [x] Secrets-in-logs audit: already done during planning — grepped every `Log(Information|Warning|Error|...)` call site across `src/` (17 call sites) plus `Console.Write*`/anything referencing ApiKey/Password/Token/Secret near a log call. Zero violations found — nothing logs a raw secret, JWT, or password anywhere today. No fix needed; documented here as the audit record the prompt asked for.
- [x] Confirm `SecretsAuditTests` (Phase 18) still passes with Serilog now also subscribed as an `ILoggerProvider` — multiple providers coexist fine, but verify.

---

### Task 2: Two-tier health checks (Api)

**Files:** `src/Clarity.Api/Clarity.Api.csproj`, `src/Clarity.Api/HealthChecks/ApiKeysHealthCheck.cs` (new), `src/Clarity.Api/Program.cs`, `src/Clarity.Api/appsettings.json`.

- [x] Add `AspNetCore.HealthChecks.NpgSql`, `AspNetCore.HealthChecks.Redis`.
- [x] New `ApiKeysHealthCheck` — presence-only, never logs/returns the actual key value:
  ```csharp
  namespace Clarity.Api.HealthChecks;

  public sealed class ApiKeysHealthCheck(IConfiguration configuration) : IHealthCheck
  {
      public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
      {
          var missing = new List<string>();
          if (string.IsNullOrWhiteSpace(configuration["RIOT_API_KEY"])) missing.Add("RIOT_API_KEY");
          if (string.IsNullOrWhiteSpace(configuration["ANTHROPIC_API_KEY"])) missing.Add("ANTHROPIC_API_KEY");

          return Task.FromResult(missing.Count == 0
              ? HealthCheckResult.Healthy()
              : HealthCheckResult.Unhealthy($"Missing configuration keys: {string.Join(", ", missing)}"));
      }
  }
  ```
- [x] `Program.cs`: read `Redis:ConnectionString` (falls back to `localhost:6379` for bare `dotnet run`), register checks:
  ```csharp
  var redisConnectionString = builder.Configuration["Redis:ConnectionString"] ?? "localhost:6379";
  builder.Services.AddHealthChecks()
      .AddNpgSql(connectionString, name: "postgres", tags: ["ready"])
      .AddRedis(redisConnectionString, name: "redis", tags: ["ready"])
      .AddCheck<ApiKeysHealthCheck>("api-keys", tags: ["ready"]);
  ```
- [x] Replace the old `MapGet("/health", ...)` with:
  ```csharp
  app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting();
  app.MapHealthChecks("/health/ready", new HealthCheckOptions
  {
      Predicate = check => check.Tags.Contains("ready"),
      ResponseWriter = WriteHealthCheckResponse,
  }).DisableRateLimiting();
  ```
  with a small local `WriteHealthCheckResponse` writing `{ status, checks: [{ name, status, description, durationMs }] }` JSON (never the connection string or key values — only check name/status/duration/description, and `description` for the DB/Redis checks is library-controlled, generic text, not a connection string).
- [x] docker-compose: read `Redis:ConnectionString` from `Redis__ConnectionString` (already set) — no compose change needed for this alone.

---

### Task 3: Metrics (`System.Diagnostics.Metrics` + Prometheus `/metrics`)

**Files:**
- New: `src/Clarity.Ingestion/Observability/IngestionMetrics.cs`
- New: `src/Clarity.Worker/Analysis/Observability/AnalysisMetrics.cs`
- New: `src/Clarity.AiCoach/Observability/CoachMetrics.cs`
- Modified: `src/Clarity.Ingestion/MatchIngestion/MatchIngestionJob.cs`, `src/Clarity.Worker/Analysis/AnalysisPipelineOrchestrator.cs`, `src/Clarity.AiCoach/CoachService.cs`
- Modified: `src/Clarity.Api/Clarity.Api.csproj`, `src/Clarity.Worker/Clarity.Worker.csproj` (+ SDK change), `src/Clarity.Worker/Dockerfile`, both `Program.cs`

- [x] `IngestionMetrics`: `Meter("Clarity.Ingestion")`, `Counter<long> JobsCompleted` tagged `outcome` (`success`/`failure`). Incremented in `MatchIngestionJob.IngestRecentMatchesAsync` (success at the return statement, failure in a `catch` that re-throws) — this single instrumentation point covers both the Worker's recurring job *and* the Api's on-demand `POST /accounts/{id}/ingest`, since both funnel through this one method.
- [x] `AnalysisMetrics`: `Meter("Clarity.Analysis")`, `Histogram<double> StageDurationMs` tagged `stage` (`reconstruct`/`knowledge`/`decisions`/`patterns`). Wrapped around the four stages in `AnalysisPipelineOrchestrator` using a `Stopwatch`.
- [x] `CoachMetrics`: `Meter("Clarity.AiCoach")`, `Counter<long> Answers` tagged `outcome` (`answered`/`guardrail_fallback`/`provider_unavailable`) — the live-service analogue of "eval pass/fail rate" (the actual golden-dataset eval sweep is a CI-only artifact with its own tracked `eval-report.md`; this metric is the closest *runtime* signal for the same underlying question: "is the Coach giving grounded answers or bailing out"). Incremented in `CoachService.AskAsync` at each return point.
- [x] Convert `Clarity.Worker` from `Microsoft.NET.Sdk.Worker` (`Host.CreateApplicationBuilder`) to `Microsoft.NET.Sdk.Web` (`WebApplication.CreateBuilder`) — DI/config surface is identical, Hangfire wiring unchanged, `host.Run()` → `app.Run()`. Add liveness-only `/health` (`Predicate = _ => false`) and `/metrics`. Dockerfile: base image `dotnet/runtime:9.0` → `dotnet/aspnet:9.0` (to match Api), `ENV ASPNETCORE_URLS=http://+:8081`, `EXPOSE 8081`. Not published to the host in the base compose file (internal network only — a future Prometheus scraper container on the same Docker network reads `worker:8081/metrics`).
- [x] Both `Program.cs`: add packages `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Exporter.Prometheus.AspNetCore`; wire:
  ```csharp
  builder.Services.AddOpenTelemetry().WithMetrics(metrics => metrics
      .AddMeter("Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel", "System.Net.Http")
      .AddMeter("Clarity.Ingestion") // Api: on-demand ingest; Worker: recurring ingest
      // Worker only:
      .AddMeter("Clarity.Analysis")
      // Api only:
      .AddMeter("Clarity.AiCoach")
      .AddPrometheusExporter());
  ```
  `app.MapPrometheusScrapingEndpoint("/metrics").DisableRateLimiting();` on both.

---

### Task 4: docker-compose split

**Files:** `infrastructure/docker-compose.yml` (modified), `infrastructure/docker-compose.override.yml` (new), `infrastructure/docker-compose.prod.yml` (new).

- [x] Base `docker-compose.yml`: keep service definitions (build/environment/volumes/depends_on/healthcheck), add `restart: unless-stopped` to `api`/`worker` (postgres/redis already have it), **remove** all `ports:` blocks (no host port publishing in the base file — it "works anywhere" including a prod host where nothing should be host-exposed by default).
- [x] New `docker-compose.override.yml` (auto-loaded alongside the base file by plain `docker compose up` — zero workflow change for local dev): the `ports:` blocks that used to live in the base file (postgres `5432`, redis `6379`, api `8080`), so `localhost:8080`/`localhost:5432`/`localhost:6379` keep working exactly as before for local development.
- [x] New `docker-compose.prod.yml` (explicit `-f docker-compose.yml -f docker-compose.prod.yml` overlay): `api` port published (needs to be reachable — assume no reverse proxy exists yet, matching current deployment reality) with `logging: driver: json-file, options: {max-size: 10m, max-file: "3"}` on every service (a standard log-rotation hygiene setting, prevents unbounded disk growth from container logs — the actual production log *shipping* is out of scope per the "no heavy stack" constraint, this is just rotation).

---

### Task 5: Harden `ci.yml`

**Files:** `.github/workflows/ci.yml`.

- [x] `dotnet test` step: exclude the slow/costly eval sweep — `dotnet test Clarity.sln --no-build --configuration Release --filter "FullyQualifiedName!~Clarity.AiCoach.Evals"`.
- [x] Frontend job: add an explicit `Typecheck` step (`npx tsc --noEmit`) before `Build`, named separately so it shows as its own status check (even though `next build` already runs `tsc` internally — a dedicated step fails faster and reads clearly in the required-checks list the prompt asks for).
- [x] Everything else (`dotnet format --verify-no-changes`, both Docker image builds, frontend lint/test/build) stays — now meaningfully green given Task 0's fix and Task 1's format fix.

---

### Task 6: `nightly.yml` (new)

**Files:** `.github/workflows/nightly.yml` (new).

- [x] Triggers: `schedule: cron: "0 4 * * *"` (nightly, 04:00 UTC) + `workflow_dispatch`.
- [x] Job `ai-coach-eval`: checkout, setup .NET, `dotnet test tests/Clarity.AiCoach.Evals`.
- [x] Job `e2e`: checkout, setup .NET + Node, start the docker-compose stack (base + override) with dummy `RIOT_API_KEY`/`ANTHROPIC_API_KEY`/a real `JWT_SIGNING_KEY` via workflow-level env or `secrets.*` fallback, wait for `api`'s `/health/ready`, apply EF migrations, `npm ci && npx playwright install --with-deps && npx playwright test`. Explicitly noted as needing first-push validation (no way to dry-run a multi-container compose-based E2E job in this environment).

---

### Task 7: `deploy.yml` (new) + `docs/deployment-guide.md` (new placeholder)

**Files:** `.github/workflows/deploy.yml` (new), `docs/deployment-guide.md` (new).

- [x] `workflow_dispatch`-only (no automatic trigger on push/merge — matches the constraint). Inputs: `git_ref` (defaults to `main`) so a specific commit/tag can be redeployed for rollback. SSH into the host (`appleboy/ssh-action` or raw `ssh` with a `secrets.DEPLOY_SSH_KEY`/`secrets.DEPLOY_HOST`/`secrets.DEPLOY_USER`), `cd` to the deploy path, `git fetch && git checkout <ref>`, `docker compose -f infrastructure/docker-compose.yml -f infrastructure/docker-compose.prod.yml up -d --build`.
- [x] `docs/deployment-guide.md`: placeholder per the prompt ("full content comes in Phase 20") — but includes the one thing explicitly requested now: the rollback procedure (re-run the `deploy` workflow with `git_ref` set to the previous known-good commit SHA or tag).

---

### Task 8: Tests

**Files:** `tests/Clarity.Api.IntegrationTests/HealthChecks/HealthEndpointTests.cs` (new).

- [x] `/health` returns 200 even with an unreachable database (bogus connection string in a dedicated factory — proves the liveness predicate truly skips every check, not just "usually fast").
- [x] `/health/ready` returns 200 when Postgres+Redis+keys are all fine (reuses the shared `ClarityWebAppFactory`/`PostgresFixture`).
- [x] `/health/ready` returns 503 when Postgres is down — a **dedicated**, non-shared `PostgreSqlBuilder` container that the test starts, confirms 200, then explicitly stops (`StopAsync`) mid-test, and confirms the next call returns 503. Never touches the shared `PostgresFixture`.
- [x] `/health/ready` returns 503 when Redis is unreachable — bogus `Redis:ConnectionString` in a dedicated factory instance.

---

### Final verification

- [x] `dotnet build` (full solution) — 0 errors.
- [x] `dotnet test` (full solution, minus the nightly-only Evals project) — 0 failures.
- [x] `dotnet format --verify-no-changes` — clean.
- [x] Frontend: `npm run build`, `npm run lint`, `npm test` — clean (modulo the one pre-existing unrelated warning).
- [x] YAML syntax check on all three workflow files.
- [x] Bring up the full docker-compose stack (base + override) and manually verify `/health`, `/health/ready` (healthy, then degraded by stopping `postgres`), `/metrics` on both `api` and `worker`.
