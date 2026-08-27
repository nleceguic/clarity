# Deployment Guide

Clarity deploys as four Docker containers (`postgres`, `redis`, `api`, `worker`) via Docker Compose,
to a single self-hosted server — this is the actual, current deployment shape; there is no
Kubernetes/orchestrator layer and none is planned at this scale.

## Production configuration

Production uses the base compose file plus the `docker-compose.prod.yml` overlay (`infrastructure/`):

```bash
docker compose -f docker-compose.yml -f docker-compose.prod.yml up -d --build
```

What the overlay changes relative to local development (`docker-compose.override.yml`, which is
**not** used in production):

- Only `api`'s port is published to the host (`${API_PORT:-8080}`) — `postgres`, `redis`, and
  `worker` stay reachable only from other containers on the compose network. `worker` additionally
  exposes `/health` and `/metrics` on an internal-only port `8081` (see `docs/troubleshooting.md` for
  how to reach it from the host if you need to).
- `json-file` log driver with rotation limits (`max-size: 10m`, `max-file: 3`) on every service —
  rotation hygiene only; there is no log shipping/aggregation at this scale (see
  `docs/troubleshooting.md` and the Observability section of the architecture notes for why that's a
  deliberate MVP scope decision, not an oversight).

Named volumes (`postgres-data`, `redis-data`) and `restart: unless-stopped` on every service are
already in the base `docker-compose.yml` — they apply in every environment, not just production.

## First-time production setup

1. Copy `infrastructure/.env.example` to `infrastructure/.env` on the server and fill in real values
   — see `docs/environment-variables.md` for what each one means. At minimum: a real `RIOT_API_KEY`,
   a real `ANTHROPIC_API_KEY`, a freshly-generated `JWT_SIGNING_KEY` (`openssl rand -base64 48` — do
   **not** ship the insecure local-dev default), a strong `POSTGRES_PASSWORD`, and `FRONTEND_ORIGIN`
   set to the real frontend's origin.
2. Bring up the stack (command above).
3. Apply database migrations — the api/worker containers do **not** auto-migrate on startup (see
   `docs/troubleshooting.md`'s migration-failure entry):
   ```bash
   dotnet ef database update --project src/Clarity.Persistence --connection "Host=<server>;Port=<port>;Database=<db>;Username=<user>;Password=<password>"
   ```
   (run this from a machine with the .NET SDK and network access to the production Postgres — either
   the server itself or your workstation via an SSH tunnel/exposed port.)
4. Confirm `curl http://<server>:<API_PORT>/health/ready` returns `200` with every check `"Healthy"`.

## Ongoing deploys — GitHub Actions

Deployment is **manual and deliberate**, not automatic on every merge to `main` — a solo-developer
project intentionally keeps a human in the loop for production changes rather than fully automating
it at this stage. Trigger it from the GitHub Actions tab:

1. Actions → **Deploy** → **Run workflow**.
2. Optionally set `git_ref` (branch, tag, or commit SHA) — defaults to `main`.
3. The workflow (`.github/workflows/deploy.yml`) SSHes into the production host (using the
   `DEPLOY_HOST`/`DEPLOY_USER`/`DEPLOY_SSH_KEY`/`DEPLOY_PATH` repository secrets), checks out that
   ref, and runs the same `docker compose ... up -d --build` command shown above.

This workflow does **not** run database migrations automatically — apply new migrations manually
(step 3 above) as part of any deploy that includes one, before or immediately after triggering the
workflow depending on whether the migration is backward-compatible with the currently-running code.

## Rollback procedure

1. Identify the last known-good commit SHA or tag (`git log` on `main`, or your own deploy history).
2. Re-run the **Deploy** workflow (Actions tab → `Deploy` → `Run workflow`), setting `git_ref` to that
   SHA or tag.
3. The workflow checks out that exact ref on the server and rebuilds/restarts the stack against it —
   no separate "rollback" workflow exists; redeploying an older ref **is** the rollback.
4. If the rollback also needs to undo a database migration, run
   `dotnet ef database update <PreviousMigrationName> --project src/Clarity.Persistence --connection "..."`
   against production **before** confirming the rollback complete — a schema newer than the code
   expects is its own failure mode.
5. Confirm recovery via `GET /health/ready` (and `/metrics`/`docker compose logs` if the incident
   needs further investigation) before considering the rollback complete.

## Required repository secrets

Configure these under Settings → Secrets and variables → Actions:

- `DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_SSH_KEY` — SSH connection details for the production host.
- `DEPLOY_PATH` — absolute path to the repository checkout on that host.

## Required branch protection (manual, one-time)

Settings → Branches → add a protection rule for `main` → enable "Require status checks to pass before
merging" → select the `build-and-test` and `frontend` jobs from `.github/workflows/ci.yml`. Do
**not** add `nightly.yml` or `deploy.yml` as required checks — both are intentionally allowed to run
independently of the merge gate (see `docs/troubleshooting.md`'s AI Coach eval entry for why
`nightly.yml` in particular is expected to go red sometimes without blocking anything).
