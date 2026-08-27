# Deployment Guide

> Placeholder — full content (server setup, secrets provisioning, monitoring runbook, etc.) lands in
> Phase 20. This document exists now only to record the rollback procedure Phase 19's `deploy.yml`
> depends on.

## Deploying

Deployment is manual and deliberate (not automatic on every merge to `main`) — trigger the `Deploy`
workflow from the Actions tab (`workflow_dispatch`), optionally specifying a `git_ref` (branch, tag,
or commit SHA). Defaults to `main`.

The workflow SSHes into the production host, checks out the requested ref, and runs:

```bash
docker compose -f infrastructure/docker-compose.yml -f infrastructure/docker-compose.prod.yml up -d --build
```

## Rollback procedure

1. Identify the last known-good commit SHA or tag (check recent deploy history / `git log` on
   `main`).
2. Re-run the `Deploy` workflow (Actions tab → `Deploy` → `Run workflow`), setting `git_ref` to that
   SHA or tag.
3. The workflow checks out that exact ref on the server and rebuilds/restarts the stack against it —
   no separate "rollback" workflow is needed, redeploying an older ref *is* the rollback.
4. Confirm recovery via `/health/ready` (and `/metrics`/logs if the incident needs further
   investigation) before considering the rollback complete.

## Required repository secrets

- `DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_SSH_KEY` — SSH connection details for the production host.
- `DEPLOY_PATH` — absolute path to the repository checkout on that host.
