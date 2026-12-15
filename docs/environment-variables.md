# Environment Variables

Cross-checked against the actual code (`grep`-ed every `Environment.GetEnvironmentVariable` and
`IConfiguration` indexer/`GetConnectionString` call across `src/`) and `infrastructure/.env.example`
as of Phase 20 — every variable below is genuinely read somewhere, and every variable in
`.env.example` is documented here. One stale comment was found and fixed during this pass (see
"Corrections found" at the bottom).

## Backend — `infrastructure/.env.example`

Copy to `infrastructure/.env` and fill in real values before deploying anywhere beyond local
development. Real values must never be committed — `.gitignore` already excludes `.env` (everything
except `.env.example` itself).

| Variable | Required? | Purpose | Example (non-secret) |
|---|---|---|---|
| `POSTGRES_DB` | Optional (default `clarity`) | Postgres database name | `clarity` |
| `POSTGRES_USER` | Optional (default `clarity`) | Postgres user | `clarity` |
| `POSTGRES_PASSWORD` | Optional (default `changeme`) | Postgres password — **change for anything beyond local dev** | `changeme` |
| `POSTGRES_PORT` | Optional (default `5432`) | Host port Postgres is published on (local-dev override only, see below) | `5432` |
| `REDIS_PORT` | Optional (default `6379`) | Host port Redis is published on (local-dev override only) | `6379` |
| `API_PORT` | Optional (default `8080`) | Host port the API is published on | `8080` |
| `RIOT_API_KEY` | **Required** | Riot Games API key — the api and worker processes throw on startup if unset. Get a personal dev key at https://developer.riotgames.com/ (expires every 24h; production access needs Riot's application process, Spec §8.3/§24) | `RGAPI-00000000-0000-0000-0000-000000000000` |
| `ANTHROPIC_API_KEY` | **Required** | Anthropic API key for the AI Coach — both processes throw on startup if unset | `sk-ant-00000000000000000000000000000000000000000000` |
| `JWT_SIGNING_KEY` | **Required** | HMAC-SHA256 signing key for access/refresh tokens (Phase 18) — the api process throws on startup if unset. Generate a real one for any non-local deployment: `openssl rand -base64 48` | `CHANGE_ME_INSECURE_DEV_ONLY_SIGNING_KEY_1234567890` |
| `FRONTEND_ORIGIN` | Optional (default `http://localhost:3000`) | The one origin the API's CORS policy allows | `http://localhost:3000` |
| `KNOWLEDGE_BACKFILL_ON_STARTUP` | Optional (default `false`) | Passed to the worker as `KnowledgeBackfill__RunOnStartup`: when `true`, the worker runs the decision knowledge backfill once at startup (see the tunables table below) | `false` |

**Where `POSTGRES_PORT`/`REDIS_PORT`/`API_PORT` apply:** the base `docker-compose.yml` publishes no
host ports at all (works unmodified on a production host, where nothing should be exposed by
default) — these three only take effect via `docker-compose.override.yml`, which `docker compose up`
auto-loads alongside the base file for local development. `docker-compose.prod.yml` only republishes
`API_PORT`. Each value is passed straight to a Compose port mapping, so it can include a host IP
(`127.0.0.1:5432`) to publish on loopback only instead of every interface.

**Computed, not set directly:** the api/worker processes read `ConnectionStrings__Default` and
`Redis__ConnectionString` (below), but neither is a raw `.env` variable — docker-compose composes
`ConnectionStrings__Default` from `POSTGRES_DB`/`POSTGRES_USER`/`POSTGRES_PASSWORD` automatically, and
`Redis__ConnectionString` is hardcoded to Redis's internal Docker DNS name (`redis:6379`) since it's
never meant to be reached from outside the compose network. Don't add either to `.env` — override
`POSTGRES_*` instead if you need a different database.

| Config key (as read by the app) | Env var equivalent | Set by |
|---|---|---|
| `ConnectionStrings:Default` | `ConnectionStrings__Default` | docker-compose, computed from `POSTGRES_*` |
| `Redis:ConnectionString` | `Redis__ConnectionString` | docker-compose, hardcoded to `redis:6379` |
| `Cors:AllowedOrigins:0` | `Cors__AllowedOrigins__0` | docker-compose, from `FRONTEND_ORIGIN` |
| `KnowledgeBackfill:RunOnStartup` | `KnowledgeBackfill__RunOnStartup` | docker-compose (worker), from `KNOWLEDGE_BACKFILL_ON_STARTUP` |

## Backend — optional tunables (appsettings.json only, no `.env` variable)

These have code-level defaults and are not wired through docker-compose today — override them via
`appsettings.json`, `appsettings.Development.json` (gitignored), or the standard ASP.NET Core
double-underscore environment-variable syntax if you genuinely need to change one:

| Config key | Default | Purpose |
|---|---|---|
| `RiotApi:PlatformRegion` | `euw1` | Riot platform region for Summoner/League lookups |
| `RiotApi:ContinentalRegion` | `europe` | Riot continental region for Match-V5 lookups |
| `JwtSettings:Issuer` / `:Audience` | `Clarity` / `ClarityClients` | JWT issuer/audience claims |
| `JwtSettings:AccessTokenExpirationMinutes` | `15` | Access token lifetime |
| `JwtSettings:RefreshTokenExpirationDays` | `7` | Refresh token lifetime |
| `RateLimiting:PermitLimit` / `:WindowSeconds` | `100` / `60` | Clarity's own per-player API rate limit (Phase 18 — distinct from the Riot-facing limiter below) |
| `RateLimiter:AppShortWindowCapacity`, `AppLongWindowCapacity`, `MatchBucketCapacity`, etc. | `RateLimiterOptions.WorkerShare()` / `AccountLinkingShare()` | Outbound Riot API token-bucket limiter tuning. The Worker (match ingestion) and the API (account linking) each read these keys for their own in-process limiter, and the defaults split the development key's budget between them: Worker 16/1 s and 90/120 s, API 4/1 s and 10/120 s. With a production key, raise both and keep their sum within the key's limits |
| `Anthropic:Model`, `Anthropic:MaxTokens`, `Anthropic:TimeoutSeconds` | see `Clarity.AiCoach.Anthropic` client defaults | LLM call tuning |
| `Ingestion:CronExpression` | Hourly (`Cron.Hourly()`) | Worker's recurring match-ingestion schedule |
| `Hangfire:QueuePollIntervalSeconds` | `2` | How often the Worker polls Hangfire's queue: the longest a requested sync stays `Queued` while the Worker is idle |
| `KnowledgeBackfill:RunOnStartup` (env `KnowledgeBackfill__RunOnStartup`) | `false` | When `true`, the worker enqueues one knowledge backfill at startup: knowledge rows for decision points that have none at their timestamp (matches analyzed before B1). Inserts knowledge rows only, never decision points; idempotent. Matches without raw JSON are skipped |

## Local tooling only — not read by the running application

| Variable | Used by | Purpose |
|---|---|---|
| `CLARITY_DB_CONNECTION_STRING` | `dotnet ef` CLI (`ClarityDbContextFactory`, design-time only) | Overrides the connection string EF Core tooling uses for `migrations add`/`database update`. Falls back to `Host=localhost;Port=5432;Database=clarity;Username=clarity;Password=changeme` — matching docker-compose's own local-dev defaults exactly, so you usually don't need to set this at all when running `dotnet ef` against a locally-running compose stack. |

## Frontend

The frontend has no `.env.example` of its own (a real gap — see the implementation issues list below)
but reads two environment variables, both with working defaults:

| Variable | Read by | Default | Purpose |
|---|---|---|---|
| `CLARITY_API_ORIGIN` | `next.config.ts` | `http://localhost:8080` | The real API's origin — Next.js rewrites `/api/v1/*` to `${CLARITY_API_ORIGIN}/api/v1/*` server-side, so the browser only ever calls same-origin paths (no CORS involved from the browser's perspective) |
| `CLARITY_E2E_DATABASE_URL` | `e2e/global-setup.ts` (Playwright only) | `postgres://clarity:changeme@localhost:5432/clarity` | Connection string the E2E fixture seed script uses — matches docker-compose's local-dev defaults |

## Corrections found during this pass

- `infrastructure/.env.example`'s `RIOT_API_KEY` comment claimed "Not read by any code yet" — stale
  since Phase 6 (ingestion has read it for many phases now, and both `api`/`worker` throw on startup
  without it). Fixed in this pass.
- No other mismatches: every variable in `.env.example` is genuinely read somewhere, and every
  backend variable actually read by the application is documented above.
