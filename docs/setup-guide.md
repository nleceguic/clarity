# Setup Guide

Every step below was actually run against a genuinely fresh clone (a separate directory, no
pre-existing `bin/`/`obj/`/`node_modules`) while writing this guide — including the exact commands,
in the exact order shown. If a step doesn't work exactly as written for you, that's a real
discrepancy worth reporting, not an expected gap.

## Prerequisites

- [Docker](https://docs.docker.com/get-docker/) with Compose v2 (`docker compose`, not the standalone
  `docker-compose`)
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- [Node.js 24+](https://nodejs.org/)
- The [`dotnet-ef`](https://learn.microsoft.com/ef/core/cli/dotnet) global tool: `dotnet tool install --global dotnet-ef` (skip if already installed)

## 1. Clone and configure

```bash
git clone <this-repository-url> clarity
cd clarity
cp infrastructure/.env.example infrastructure/.env
```

The defaults in `.env` work as-is for local development — you don't need a real Riot or Anthropic API
key to bring the stack up and look around with fixture data (see step 4). See
`docs/environment-variables.md` for what every variable means and when you'll actually need a real
value.

On a host with a public IP or other Docker stacks, change two things before step 2. Docker-published
ports bypass the host firewall, and the defaults publish on every interface under the project name
`infrastructure` (the directory name):

```bash
COMPOSE_PROJECT_NAME=clarity
POSTGRES_PORT=127.0.0.1:5432
REDIS_PORT=127.0.0.1:6379
API_PORT=127.0.0.1:8080
```

Likewise, run the frontend with `npx next dev -H 127.0.0.1` there; `npm run dev` listens on all
interfaces.

## 2. Start the backend stack

```bash
cd infrastructure
docker compose up -d --build
cd ..
```

This starts `postgres`, `redis`, `api`, and `worker`. `docker-compose.override.yml` (present
alongside the base file) is auto-loaded by plain `docker compose up` — no extra flags needed — and
publishes the ports below for local access:

- API: http://localhost:8080
- Postgres: `localhost:5432`
- Redis: `localhost:6379`

Confirm it's actually up before continuing:

```bash
curl http://localhost:8080/health
```

Expect `Healthy`. If you don't get that, see `docs/troubleshooting.md`'s health-check-failures entry
before proceeding.

## 3. Apply the database schema

```bash
dotnet restore Clarity.sln
dotnet ef database update --project src/Clarity.Persistence
```

The `dotnet restore` first is required on a fresh clone — `dotnet ef` needs the solution's NuGet
packages restored before it can build the design-time context, and a fresh clone has no `obj/`
directories yet (this is the one step this guide's own verification pass caught missing; skipping it
produces `NETSDK1004: Assets file ... not found. Run a NuGet package restore`).

The api/worker containers do **not** auto-apply migrations on startup — you need to run this after
every fresh `docker compose up` against a new/empty volume, and again after pulling any change that
adds a new migration.

## 4. Load fixture data

The repository's own Playwright E2E fixture is a complete, realistic seeded match (one player, one
linked account, one match with a full timeline, decision points, patterns, and a champion
recommendation) — reuse it directly to get a populated dashboard without needing a real Riot account:

```bash
cd infrastructure
docker compose exec -T postgres psql -U clarity -d clarity < ../frontend/e2e/fixtures/seed.sql
cd ..
```

(idempotent — safe to re-run any time you want to reset the fixture data back to its known state.)

Confirm it loaded by logging in as the seeded player and checking their matches:

```bash
curl -s -X POST http://localhost:8080/api/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"e2e-dev-player@test.clarity.dev","password":"correct-horse-battery-staple"}'
```

Copy the `accessToken` from the response, then:

```bash
curl -s http://localhost:8080/api/v1/matches -H "Authorization: Bearer <accessToken>"
```

You should see one match (`riotMatchId: "EUW1_E2E00000001"`).

## 5. Run the frontend

```bash
cd frontend
npm install
npm run dev
```

Open http://localhost:3000/login and log in with the same seeded credentials as step 4
(`e2e-dev-player@test.clarity.dev` / `correct-horse-battery-staple`). You should land on the
dashboard and see the seeded match.

(`next.config.ts` rewrites `/api/v1/*` to the API container's published port automatically — no
extra frontend configuration needed for this local setup.)

## Next steps

- Browse the raw OpenAPI spec at http://localhost:8080/swagger/v1/swagger.json. The interactive
  Swagger UI at `/swagger` only renders in the `Development` ASP.NET Core environment, which the
  docker-compose stack does not set (see `docs/troubleshooting.md`) — to browse it interactively, run
  the API directly instead: `dotnet run --project src/Clarity.Api` (defaults to `Development`), then
  visit http://localhost:5xxx/swagger (the exact port is printed on startup).
- `docs/development-guide.md` — coding conventions, testing workflow, Git strategy.
- `docs/architecture.md` — how the pieces fit together.
- `docs/troubleshooting.md` — if anything above didn't behave as documented.
