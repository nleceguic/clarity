# Troubleshooting

No automated alerting exists in this system by design (a deliberate MVP scope decision — see
`docs/architecture.md`'s observability notes: at this scale, a single-operator self-hosted
deployment, an alerting pipeline is more operational overhead than the failure rate justifies).
Every entry below is a **manual** diagnostic procedure — run these when something looks wrong, not
triggered automatically.

## Ingestion is rate-limited by Riot

**Symptom:** match ingestion (a sync run started by `POST /api/v1/accounts/{id}/ingest` or account
linking, or the worker's hourly recurring job) is slow; a run stays in `Fetching` with
`matchesFetched` advancing slowly. Account linking itself can return 503 with a `Retry-After` header.

**Why:** `Clarity.Ingestion.RateLimiting`'s token-bucket limiter is deliberately conservative about
Riot's own per-key rate limits (Phase 6) — this is expected behavior under sustained ingestion load,
not a bug.

**Diagnose:**

```bash
docker compose -f infrastructure/docker-compose.yml -f infrastructure/docker-compose.override.yml logs worker | grep -i "rate limit"
```

Look for `"Rate limited by Riot; backing off {RetryAfter} before retrying."` (logged by
`MatchIngestionJob`) — this confirms the limiter is working as designed and will resume
automatically. If ingestion never recovers, check the actual Riot API key's rate limit tier at
https://developer.riotgames.com/ — a personal development key has a much lower limit than a
production key.

**Manual fix:** none needed for transient backoff. Only the worker calls Riot's match endpoints, so
throttling shows up in the worker's logs and in the run's progress counters, never as an API error.
If an account is stuck, see the next entry.

## A sync or analysis run is stuck or failed

**Symptom:** `GET /api/v1/analysis/{runId}` keeps returning `Queued`, `Fetching` or `Analyzing` with an
`updatedAtUtc` that no longer moves, or ends `Failed` / `PartiallyCompleted`.

**How runs work:** the API stores the run in `analysis.analysis_runs` and enqueues a Hangfire job into
the `hangfire` schema. The worker executes it and writes progress after every match and step. See
`docs/architecture.md`, "Asynchronous sync and analysis runs".

**Diagnose:**

```sql
-- The run itself
select status, current_step, matches_total, matches_fetched, matches_to_analyze, matches_analyzed,
       matches_failed, failures, error_code, updated_at_utc
from analysis.analysis_runs where id = '<runId>';

-- Its Hangfire job (state: Enqueued, Processing, Succeeded, Failed, Deleted)
select j.id, j.statename, j.createdat from hangfire.job j
where j.arguments::text like '%<runId>%';
```

```bash
docker compose -f infrastructure/docker-compose.yml -f infrastructure/docker-compose.override.yml logs worker | grep "<runId>"
```

- **`Queued`, job `Enqueued`:** no worker is running or the worker can't reach Postgres. Check
  `docker compose ps worker` and the worker's `/health`.
- **Active, `updated_at_utc` frozen, job `Processing`:** the worker died mid-run. Hangfire re-runs the
  job when a worker comes back, and the run restarts from its first step (safe: stored matches and
  analyzed participants are skipped).
- **Active, no job row or job `Failed`/`Deleted`:** the job is lost. Nothing to do by hand: 30 minutes
  after the last progress write, the next sync request for that account marks the run
  `Failed`/`Interrupted` and starts a new one.
- **`Failed`:** `error_code` says why. `RiotApiUnavailable` / `RiotDataUnreadable`: the match id list
  could not be fetched (Riot outage, unreadable payload). `RiotApiKeyRejected`: Riot answered 401/403,
  so `RIOT_API_KEY` is missing, expired or revoked (development keys expire every 24 h); replace it and
  restart the api and the worker. Account linking returns `503` with the same cause. `AllMatchesFailed`: every
  match failed, look at the worker log lines for each `riotMatchId` in `failures`. `AccountNotFound`:
  the account was unlinked while the run was queued. `EnqueueFailed`: the API could not write to
  Hangfire's storage (check the API logs). `Internal`: unexpected exception, logged by the worker as
  `Analysis run {RunId} failed`.
- **`PartiallyCompleted`:** `failures` lists each failed match (`FetchMatch`, `AnalyzeMatch`) and each
  failed player-level step (`Profile`, `Patterns`, `ChampionRecommendations`). Failed matches are
  retried by the next sync, or by `POST /api/v1/analysis/run` for analysis failures. The worker log
  has the exception for each one.

**Manual fix:** start a new run with `POST /api/v1/accounts/{accountId}/ingest`. While a run is
active, that returns the same run instead of starting another. Never delete `analysis_runs` rows
or Hangfire jobs by hand to "unstick" an account; the 30-minute takeover handles lost runs.

**`analysis.analysis_runs` does not exist** (`42P01` in the API or worker logs): the
`AddAnalysisRuns` migration has not been applied. See "Database migration failure" below.

## Database migration failure

**Symptom:** `dotnet ef database update` errors out, or the api/worker containers throw
`Npgsql.PostgresException`/EF Core migration errors on startup (check with `docker compose logs api`).

**Why:** the api/worker containers do **not** auto-apply EF Core migrations on startup — this is a
deliberate current gap (flagged, not silently worked around) rather than a hidden feature; migrations
must always be applied manually.

**Diagnose:**

```bash
dotnet ef migrations list --project src/Clarity.Persistence --connection "Host=localhost;Port=5432;Database=clarity;Username=clarity;Password=changeme"
```

Migrations marked `(Pending)` haven't been applied to that database yet. Compare against
`src/Clarity.Persistence/Migrations/` in the code you're running — a mismatch (code expects a
migration the database doesn't have) is the single most common cause of a fresh deploy failing.

**Fix:**

```bash
dotnet ef database update --project src/Clarity.Persistence --connection "<the real connection string>"
```

If a specific migration fails partway through (rare — usually a data-shape issue in a custom
migration), inspect the migration's `Up()` method in `src/Clarity.Persistence/Migrations/` and the
exact Postgres error; EF Core migrations in this project run inside a transaction by default, so a
failed migration doesn't leave the schema half-updated.

## AI Coach eval regression

**Symptom:** the `nightly.yml` workflow's `ai-coach-eval` job is red, or
`dotnet test tests/Clarity.AiCoach.Evals` fails locally.

**Why this is allowed to happen without blocking anything:** the golden-dataset eval sweep
(`Clarity.AiCoach.Evals`) is deliberately excluded from the required-on-every-push CI workflow
(`ci.yml`) — it's slow, and in a future mode where it calls the real Anthropic API it would also cost
LLM tokens on every push. It runs nightly plus on-demand instead, and a red nightly run is
**informational**, not merge-blocking.

**Diagnose:**

```bash
dotnet test tests/Clarity.AiCoach.Evals --configuration Release
```

The failure message lists exactly which golden example failed and why (e.g.
`Missing required content: "0.75"`) — `EvalReportWriter` also rewrites
`tests/Clarity.AiCoach.Evals/EvalResults/eval-report.md` whenever the results change (a run with
identical results leaves it untouched, timestamp included), which is the tracked artifact
`docs/architecture.md`'s observability table refers to for comparing consecutive runs.

**Fix:** this is a content/prompt-quality regression, not an infrastructure issue — compare the
failing example's actual output against `tests/Clarity.AiCoach.Evals/GoldenDataset.cs`'s expected
content and either fix the prompt/guardrail logic in `Clarity.AiCoach` (if the regression is real) or
update the golden dataset's expectation (only if the expectation itself was wrong — same
never-silently-edit-to-make-it-pass discipline as the analysis engines' golden-output tests, see
`docs/development-guide.md`).

## Health check failures

**Symptom:** `GET /health/ready` returns `503`, or a container's `docker compose ps` shows it as
unhealthy/restarting.

**Diagnose — start with the readiness endpoint itself, it tells you exactly which dependency is down:**

```bash
curl -s http://localhost:8080/health/ready
```

(pipe through `| jq .`/`| python -m json.tool` for pretty-printing if you have either installed —
neither is required, the raw output is already small enough to read directly.) Returns e.g.:

```json
{"status":"Unhealthy","checks":[{"name":"postgres","status":"Unhealthy","description":"...","durationMs":6.2},{"name":"redis","status":"Healthy","description":null,"durationMs":1.8},{"name":"api-keys","status":"Healthy","description":null,"durationMs":0.06}]}
```

- **`postgres` unhealthy** → `docker compose ps postgres` (is the container even running?) →
  `docker compose logs postgres` → confirm `POSTGRES_PASSWORD`/`POSTGRES_DB`/`POSTGRES_USER` in
  `.env` match what the `api`/`worker` containers were started with (a `.env` change after the
  containers were first created doesn't retroactively apply — recreate them:
  `docker compose up -d --force-recreate`).
- **`redis` unhealthy** → same pattern, `docker compose logs redis`.
- **`api-keys` unhealthy** → `RIOT_API_KEY` or `ANTHROPIC_API_KEY` is empty/whitespace in the running
  container's environment — check `docker compose config` renders the value you expect from `.env`.

**`GET /health` (liveness) should never return anything but `200`** while the process is up at all —
if it's unreachable, the process itself is down or hasn't started; check `docker compose logs api` /
`docker compose logs worker` for a startup exception instead (liveness deliberately checks nothing,
so a liveness failure is a process-level problem, not a dependency problem).

**Worker's health/metrics endpoints** are on an internal-only port (`8081`, not published to the
host) — reach them from another container on the same network:

```bash
docker run --rm --network infrastructure_default curlimages/curl -s http://worker:8081/health
```

## General: reading structured logs

Every log line is a single JSON object (Serilog's compact format) outside Development mode, tagged
with a `TraceId` matching the request that produced it:

```bash
docker compose logs api | grep '"TraceId":"<the-id-from-a-failed-response>"'
```

traces one request's full server-side story end to end.
