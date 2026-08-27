# ClarityAgent — Desktop Agent (Phase 17, REQ-REPLAY-001)

A minimal Windows-only background agent that lets Clarity's frontend offer a "View in Replay"
button backed by a real signal: whether a `.rofl` replay file for a given match already exists
on this machine.

## Scope boundary (read this first)

Per the Project Spec's feasibility research (§9.3), full `.rofl` parsing was ruled **not
feasible** for production. This agent deliberately does none of that. It only:

1. Lists `.rofl` files in a directory (OS file listing: name, size, last-write time).
2. Extracts a Riot match ID from each **filename** — never from the file's contents.
3. Hands a file off to the OS's default file-association handler (`Process.Start` with
   `UseShellExecute = true`) — the same thing that happens when you double-click the file in
   Explorer.
4. Serves a tiny `localhost`-only HTTP API reporting availability and triggering that handoff.

No code path anywhere in this project opens, reads, decrypts, or otherwise inspects the binary
contents of a `.rofl` file. Verified by code review — `Directory.EnumerateFiles`, `FileInfo`,
and `File.Exists` are the only filesystem calls that touch `.rofl` files, all of which stop at
OS-level metadata.

No network calls are made to Clarity's backend from this project — the only network surface is
the local HTTP listener itself, bound to `127.0.0.1`.

## Projects

- `ClarityAgent/` — the agent itself (tray icon + local HTTP API).
  - `ReplayFileLocator.cs` — scans a directory for `.rofl` files, extracts match IDs from
    filenames.
  - `ReplayLauncher.cs` — launches a replay file via OS file association.
  - `LocalReplayEndpoints.cs` — pure request/response logic for the HTTP API (no HTTP host
    dependency, so it's trivially unit-testable).
  - `ClarityAgentWebApp.cs` — wires that logic into a minimal ASP.NET Core app exposing
    `GET /local-replays?matchIds=a,b,c` and `GET /launch-replay?matchId=a`.
  - `ClarityAgentTrayApp.cs` — the tray icon (NotifyIcon) + Quit menu, hosting the web app.
  - `Program.cs` — entry point.
- `ClarityAgent.Tests/` — xUnit tests (filename parsing, HTTP request/response handling over a
  real loopback socket, launcher's guard clause). No real League installation is required.

These projects are **not** added to the root `Clarity.sln` (this phase's instructions scope
changes to `desktop/` only). Build and test them directly:

```
dotnet build desktop/ClarityAgent/ClarityAgent.csproj
dotnet test desktop/ClarityAgent.Tests/ClarityAgent.Tests.csproj
```

## Filename convention (an assumption — please confirm)

The League client is commonly observed to name replay files `{PlatformId}-{GameId}.rofl` (e.g.
`NA1-4432157821.rofl`), which this agent converts to the `{PLATFORM}_{GAMEID}` match ID format
used elsewhere in Clarity (`NA1_4432157821`) by upper-casing the platform code and swapping the
hyphen for an underscore. This is a widely-documented community convention, not something
confirmed against Riot's own documentation (there isn't any — this is exactly the kind of
undocumented-interface fragility the Spec's feasibility research warned about). **Please verify
this against your own `Replays` folder** as part of the manual E2E test below, and if your
filenames differ, `ReplayFileLocator`'s regex is the only place that needs to change.

## HTTP API

Bound explicitly to `127.0.0.1` (never `0.0.0.0`), default port `53214`.

- `GET /local-replays?matchIds=NA1_1,NA1_2` → `{"NA1_1": true, "NA1_2": false}`
- `GET /launch-replay?matchId=NA1_1` → `200 OK` and launches the replay, `404` if no local file
  matches, `400` if `matchId` is missing.

No authentication is required for these endpoints (consistent with the rest of the codebase
using placeholder/no auth until Phase 18's security hardening pass — see Spec §9.4). CORS
responses only reflect `http://localhost:*` / `http://127.0.0.1:*` origins, so a page on another
domain can't read the response even though, like any unauthenticated localhost server, it could
still cause the request to be sent. The practical impact of that is low: the only action
available is launching a replay the user has already downloaded, identified only by a match ID
they'd have to already know. Do not expose this port beyond loopback.

## Timestamp-seek: not implemented, by design

No genuinely documented, stable League client launch parameter for seeking to a specific replay
timestamp was found. Rather than guess at one (undocumented flags are exactly what the Spec's
feasibility research says to avoid), `ReplayLauncher` always opens the replay from the start and
lets the user seek manually inside the League client's own replay UI. **If you know of a current,
stable timestamp-seek launch parameter, confirm it against the actual client behavior before
wiring it in** — client-side replay tooling has historically broken across patches.

## Manual end-to-end test (requires a real League of Legends installation)

This cannot run in CI. Do this on a machine with League of Legends installed and at least one
local replay file.

1. Confirm your replay folder and filename convention:
   - Open `%USERPROFILE%\Documents\League of Legends\Replays` (or wherever your client is
     configured to save replays — this is configurable per-installation).
   - Confirm it contains `.rofl` files and note their naming pattern. If it doesn't match
     `{PlatformId}-{GameId}.rofl`, adjust `ReplayFileLocator`'s regex before continuing.
2. Build and run the agent:
   ```
   dotnet run --project desktop/ClarityAgent/ClarityAgent.csproj
   ```
   Confirm a tray icon appears in the notification area, and that right-clicking it shows a
   "Quit" option that exits the process cleanly.
3. Verify the availability endpoint against a replay you actually have:
   ```
   curl "http://127.0.0.1:53214/local-replays?matchIds=<A_REAL_MATCH_ID>,NA1_0000000000"
   ```
   Confirm the real match ID reports `true` and the made-up one reports `false`.
4. Verify the launch endpoint:
   ```
   curl "http://127.0.0.1:53214/launch-replay?matchId=<A_REAL_MATCH_ID>"
   ```
   Confirm the League client opens and begins loading that replay (from the start — see the
   timestamp-seek note above). Confirm a non-existent match ID returns `404` instead of doing
   anything.
5. Quit the agent via the tray icon and confirm the process exits and the port is released
   (a repeat `curl` should fail to connect).

## OS target

Windows only (`net9.0-windows`, `System.Windows.Forms` for the tray icon). League of Legends
replay files and the default `Replays` directory convention are Windows/Mac-specific to begin
with, and Windows is this developer's actual environment for playing League, so it's the only
target implemented. Supporting macOS would need a different tray-icon mechanism and a different
default replay path and was out of scope for this phase.
