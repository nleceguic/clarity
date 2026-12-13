<div align="center">

# Clarity

**Decision-quality coaching for League of Legends jungle players.**

</div>

## What Clarity is

Clarity is a decision-quality coaching platform for League of Legends. It ingests a player's ranked
match history via the official Riot Games API, reconstructs what the player could plausibly have
known at each moment (the Player Knowledge Engine), detects discrete decision points, scores each
one on three independent axes (observable quality, true-state quality, counterfactual value),
classifies recurring errors and strengths across many games, traces root causes, generates
personalized prevention rules, and recommends champions that fit the player's demonstrated skill and
style — not generic tier-list winrate. An AI Coach layer sits strictly on top of this already-structured
output and is only permitted to explain it, never to invent classifications the deterministic engines
did not already produce.

**The problem it solves.** Existing tools — stat sites, generic AI-coaching apps — either show
aggregate numbers with no causal story, or generate single-game, outcome-anchored commentary. None
separate decision quality from outcome, and none explicitly model the player's own information state
at the moment of a decision. Clarity's technical differentiation is built around closing that gap.

**Current scope.** Account linking and match ingestion; deterministic game-state reconstruction; the
Player Knowledge Engine; the Decision Engine (jungle-role decision types: gank, invade, objective
contest, recall, reset); the Error and Strength Engines; the Pattern Engine; the Prevention Engine
with root-cause analysis; the Champion Advisor; the AI Coach; a REST API secured with JWT auth; a
Next.js dashboard and match-report UI with an interactive timeline; a desktop agent for opportunistic
replay deep-linking; and the security, observability, testing, and CI/CD scaffolding to run all of
this in production. Duo-queue coordination analysis is explicitly **out of scope** for this release
(post-MVP roadmap item) — the API route exists as a stub returning `501 Not Implemented` so the
contract is stable, but no logic sits behind it.

## Quick start

Requires [Docker](https://docs.docker.com/get-docker/) (with Compose) and, for local frontend/backend
development outside containers, [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) and
[Node.js 24+](https://nodejs.org/).

```bash
git clone <this-repository-url>
cd clarity
cp infrastructure/.env.example infrastructure/.env
# Edit infrastructure/.env — at minimum, drop in a real RIOT_API_KEY if you intend to link a real
# account; the other defaults work as-is on a single-user workstation. On a host with a public IP
# or other Docker stacks, bind the ports to 127.0.0.1 first (docs/setup-guide.md, step 1).
cd infrastructure
docker compose up -d --build
```

That starts Postgres, Redis, the API, and the background worker (`docker-compose.override.yml`,
alongside the base file, also publishes the ports below — no extra flags needed for local dev). Then
apply the database schema:

```bash
cd ..
dotnet ef database update --project src/Clarity.Persistence
```

- API: http://localhost:8080 (interactive OpenAPI docs at http://localhost:8080/swagger)
- Postgres: `localhost:5432` — Redis: `localhost:6379`

To run the frontend locally against that stack:

```bash
cd frontend
npm install
npm run dev
```

Frontend: http://localhost:3000

For the full step-by-step walkthrough — including seeding fixture data so the dashboard has
something to show — see **[docs/setup-guide.md](docs/setup-guide.md)**.

## API documentation

The REST API is fully self-documented via OpenAPI, generated directly from the live controllers.
`GET /swagger/v1/swagger.json` (the raw spec) is always available. The interactive **Swagger UI** at
`/swagger` only renders when the process is running in the ASP.NET Core `Development` environment —
that's the default for `dotnet run`, but **not** the docker-compose stack (no `ASPNETCORE_ENVIRONMENT`
is set there, so it defaults to `Production`; see `docs/troubleshooting.md`). Either source is the
authoritative, always-current reference for every endpoint, request/response shape, and auth
requirement — this repo deliberately doesn't hand-duplicate that into a markdown file that could
drift out of sync with the real code.

## Documentation

| Doc | What's in it |
|---|---|
| [docs/architecture.md](docs/architecture.md) | The modular monolith structure, enforced module boundaries, data flow, and the analysis pipeline's actual stages |
| [docs/setup-guide.md](docs/setup-guide.md) | From a fresh clone to a running local instance with fixture data loaded |
| [docs/development-guide.md](docs/development-guide.md) | Coding conventions, the fixture/golden-output testing workflow, Git strategy |
| [docs/environment-variables.md](docs/environment-variables.md) | Every environment variable the application reads, purpose, required/optional, example value |
| [docs/deployment-guide.md](docs/deployment-guide.md) | Production deployment procedure and rollback |
| [docs/troubleshooting.md](docs/troubleshooting.md) | Common failure modes and manual diagnostic procedures |

## Tech stack

C# / .NET 9 (ASP.NET Core API + a separate `Clarity.Worker` background process), PostgreSQL 16,
Redis, a dependency-free `Clarity.Analysis` engine library, an LLM-backed `Clarity.AiCoach` module
(Anthropic), a Next.js/TypeScript frontend, and Docker Compose deployment with GitHub Actions CI/CD.
See [docs/architecture.md](docs/architecture.md) for the full breakdown.
