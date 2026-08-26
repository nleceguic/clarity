# Frontend UI — Dashboard, Match Report, Timeline, Champion Advisor, Training (Phase 16 / REQ-UI-001) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Next.js 15 App Router frontend under `frontend/` that renders the Dashboard, Match Report + interactive Timeline, Champion Advisor, and Training pages entirely from real Phase 14 API data, matching Project Spec §3 (brand) and the MVP field lists in §27, with SWR data fetching, Vitest component tests, and a Playwright E2E happy path against the real docker-compose stack.

**Architecture:** Client Components fetch through SWR hooks that call a typed `lib/api-client.ts` (hand-written from the real `Clarity.Contracts` C# records, not guessed). Browser requests hit same-origin `/api/v1/*`, which `next.config.ts` rewrites server-side to the real API — this sidesteps a real gap found in `Clarity.Api/Program.cs` (no CORS middleware configured), without touching backend code. A fixed dev-mode GUID is sent as `X-Player-Id` on every request via a `fetch` wrapper, clearly flagged as a Phase 18 placeholder.

**Tech Stack:** Next.js 15 (App Router, TypeScript), Tailwind CSS v4, SWR, Vitest + React Testing Library, Playwright, `pg` (E2E seed script only).

## Key research findings (read directly from the real spec/PDF text-extract and the real backend source, not assumed)

- **The Phase 16 prompt's section numbers don't fully match `clarity-technical-specification.pdf`'s own table of contents**, and this matters because two of the colors/fields depend on which document is right:
  - §3 "Brand Identity" **does match** — confirmed verbatim: navy `#0B1F3A`, primary blue `#123A6B`, accent blue `#4A7FC7`, white/off-white surfaces, restrained accent colors *only* for severity coding, never neon/RGB gradients, single clean grotesk/sans family, generous whitespace, tabular numerals for stats, no skulls/esport slashes/glow effects.
  - §41 **does not exist** — the spec's TOC ends at §34 (Appendix). Not used for anything since §3 alone already gives every brand fact needed.
  - §15/§17/§25 in the Phase 16 prompt (training mock / timeline / dashboard mock) turn out, on reading the actual text, to be `Section N **of the brief**` — an earlier, separate document not present in this repo, with its own numbering distinct from this technical-specification.pdf's §15 "Error Engine" / §17 "Prevention Engine" / §25 "Testing Strategy". The **content itself is still real and confirmed**, just filed under different numbers than the prompt states: the dashboard field list (winrate, decision quality, top strength, top weakness, current focus, most improved, one recurring pattern) is §27 "MVP Definition" point 9, verbatim. Noted here so nobody goes looking for a "§41" or "§25 dashboard mock" section in the real PDF and concludes it's missing — it's under different, real numbers.
- **No `decision quality` aggregate exists anywhere in the backend** — not in `PlayerProfileResponse`, not in the `PlayerProfile` domain entity (`src/Clarity.Domain/Entities/PlayerProfile.cs`, 8 scalar fields, none of them a quality score). The dashboard's "decision quality" stat (§27 point 9) has no source. Per the phase constraints ("tell me rather than silently changing the backend contract"), Task 3 renders this stat as an explicit "not yet available from the API" state rather than fabricating a client-side aggregate (which would also violate the phase's own "no business logic in the frontend" rule) or silently dropping the requirement.
- **`GET /api/v1/champions/recommendations` is honestly empty in the current backend** — `ChampionsController`'s own doc comment says the Fit Score/bucketer engines exist but nothing yet computes real `ChampionRecommendation` rows in production. The frontend renders all four bucket sections unconditionally (each with its own empty state) rather than only showing buckets that happen to have data — this is what "all four buckets render" in the E2E acceptance criterion means here, and it's the only honest reading given this documented gap.
- **The API sets no CORS headers** (`grep`-confirmed against `Program.cs` — no `AddCors`/`UseCors`). Rather than requiring a backend change (out of scope this phase) or fighting the browser's CORS policy, `next.config.ts` proxies `/api/v1/*` to the real API server-side (`rewrites()`), so browser requests stay same-origin. Disclosed here since it's a real cross-boundary discovery, even though it's fully resolved on the frontend side.
- **No seeding mechanism exists** for realistic Match/Decision/Pattern/ChampionRecommendation data (confirmed: no seed scripts anywhere in `src/`, `infrastructure/`, or `docs/`), and the real ingestion pipeline needs a live Riot API key and an async Worker run — not usable for a deterministic E2E fixture. Per the "only touch `frontend/`" constraint, Task 9 builds a minimal **direct-SQL seed script living entirely under `frontend/e2e/`**, derived field-for-field from the real EF Core schema (`ClarityDbContextModelSnapshot.cs` + the `*Configuration.cs` files — table/column names below are read from there, not guessed). This is a disclosed trade-off: it couples an E2E fixture to the backend's internal schema (not a stable contract, unlike the versioned REST API), which is acceptable for throwaway/regeneratable test data but will need updating if that schema changes — flagged explicitly rather than silently built.
- **Hand-written TypeScript types**, not OpenAPI codegen — the phase prompt explicitly allows either. Every `Clarity.Contracts` record was read directly from source (`src/Clarity.Contracts/**/*.cs`) so the TS shapes are exact, not guessed, and this avoids taking on a codegen toolchain dependency for four pages' worth of types.
- ASP.NET Core's default MVC JSON serializer (no `AddJsonOptions` override found in `Program.cs`) uses **camelCase property names** and calls `.ToString()` on every enum before it reaches a DTO (confirmed in each controller, e.g. `pattern.Trend.ToString()`) — so wire values are exact PascalCase enum member names as strings (e.g. `"Increasing"`, `"BestFit"`, `"GankError"`, `"Good"`). TS types below use camelCase fields and string-literal unions matching the real enum members from `src/Clarity.Domain/Enums/*.cs`, `src/Clarity.Domain/ValueObjects/DecisionQuality.cs`, `src/Clarity.Domain/Entities/{Pattern,RootCause,ChampionRecommendation}.cs`.
- **`ChampionFitBucket` enum values are `BestFit`/`Potential`/`Challenge`/`Avoid`** (PascalCase, no spaces) — the spec's display labels ("BEST FIT", "POTENTIAL", "CHALLENGE", "AVOID") are a presentation concern, handled by one small display-label map in the champions page, not by changing the wire format.

## File Structure

```
frontend/
  next.config.ts                          -- rewrites() proxy to the real API (no backend CORS change needed)
  package.json, tsconfig.json             -- from `create-next-app`, not hand-authored
  app/
    globals.css                           -- Tailwind v4 + brand @theme tokens (Spec §3)
    layout.tsx                            -- root layout: fonts, NavBar, DevPlayerBanner
    page.tsx                              -- redirects to /dashboard
    dashboard/page.tsx
    champions/page.tsx
    training/page.tsx
    matches/[id]/page.tsx
  components/
    layout/NavBar.tsx
    layout/DevPlayerBanner.tsx
    dashboard/StatCard.tsx
    dashboard/StatCard.test.tsx
    dashboard/InsufficientDataNotice.tsx
    champions/ChampionBucketSection.tsx
    champions/ChampionBucketSection.test.tsx
    training/TrainingGoalCard.tsx
    training/TrainingGoalCard.test.tsx
    matches/DecisionQualityBreakdown.tsx
    matches/DecisionQualityBreakdown.test.tsx
    matches/MatchTimeline.tsx
    matches/MatchTimeline.test.tsx
    matches/DecisionDetailCard.tsx
    matches/ReplayButton.tsx
    matches/ReplayButton.test.tsx
  lib/
    api-client.ts                         -- types + typed fetch functions (hand-written from Clarity.Contracts)
    api-client.test.ts
    dev-player.ts                         -- placeholder X-Player-Id constant + fetch wrapper
    theme.ts                              -- brand color constants (Spec §3) for non-Tailwind (chart/JS) use
    format.ts                             -- shared number/date formatting (tabular numerals, percentages)
  vitest.config.ts
  vitest.setup.ts
  e2e/
    fixtures/seed.sql                     -- direct-SQL fixture data (disclosed trade-off, see research notes)
    fixtures/seed.ts                      -- runs seed.sql against Postgres via `pg`
    global-setup.ts                       -- Playwright global setup: runs the seed
    happy-path.spec.ts
  playwright.config.ts

.github/workflows/ci.yml                  -- MODIFY: add a frontend job (build/lint/test) alongside the existing .NET job
```

---

### Task 1: Scaffold Next.js 15 app, Tailwind brand theme, root layout

**Files:**
- Create: `frontend/` (via `create-next-app`, then modified)
- Modify: `frontend/app/globals.css`
- Create: `frontend/lib/theme.ts`
- Create: `frontend/app/layout.tsx`
- Create: `frontend/components/layout/NavBar.tsx`
- Create: `frontend/components/layout/DevPlayerBanner.tsx`
- Modify: `frontend/app/page.tsx`

**Interfaces:**
- Produces: `BRAND_COLORS` constant (`navy`, `primaryBlue`, `accentBlue`, `surface`, `surfaceMuted`) from `lib/theme.ts`, used by every later task that needs a JS-side color (charts, inline styles) rather than a Tailwind utility class.

- [ ] **Step 1: Scaffold the project**

Run from the repo root:

```bash
npx create-next-app@latest frontend --typescript --tailwind --app --eslint --src-dir=false --import-alias "@/*" --no-turbopack
```

Answer "Yes" to any Tailwind v4 prompt if asked. Do not add any UI component library — Tailwind utilities only, per the phase's "no component library beyond Tailwind utilities unless a genuine need arises" instruction.

- [ ] **Step 2: Add the brand theme to `globals.css`**

Open the generated `frontend/app/globals.css`. Tailwind v4 declares design tokens via `@theme` directly in CSS (no `tailwind.config.ts` needed for simple color tokens). Replace its contents with:

```css
@import "tailwindcss";

@theme {
  --color-navy: #0B1F3A;
  --color-primary-blue: #123A6B;
  --color-accent-blue: #4A7FC7;
  --color-surface: #FFFFFF;
  --color-surface-muted: #F4F6F9;
  --color-severity-high: #B3261E;
  --color-severity-medium: #B26A1E;
  --color-severity-low: #1E7A4C;
  --font-sans: "Inter", ui-sans-serif, system-ui, sans-serif;
}

body {
  background-color: var(--color-surface-muted);
  color: var(--color-navy);
  font-feature-settings: "tnum" 1; /* tabular numerals for stats, per Spec §3 */
}
```

`--color-severity-*` exist because §3 explicitly reserves accent color for severity coding only, never decoration — Task 6/7's error severity badges (`High`/`Medium`/`Low`, the real `Error.Severity` values) are the only place these get used.

- [ ] **Step 3: Write `lib/theme.ts`**

```typescript
// frontend/lib/theme.ts
// Brand palette (Project Spec §3) for contexts that can't use a Tailwind class directly
// (inline SVG/canvas timeline drawing, dynamic style objects). Tailwind utilities
// (bg-navy, text-accent-blue, etc.) are the default for everything else.
export const BRAND_COLORS = {
  navy: "#0B1F3A",
  primaryBlue: "#123A6B",
  accentBlue: "#4A7FC7",
  surface: "#FFFFFF",
  surfaceMuted: "#F4F6F9",
  severityHigh: "#B3261E",
  severityMedium: "#B26A1E",
  severityLow: "#1E7A4C",
} as const;
```

- [ ] **Step 4: Write the root layout with NavBar + dev-mode banner**

```typescript
// frontend/components/layout/NavBar.tsx
import Link from "next/link";

const LINKS = [
  { href: "/dashboard", label: "Dashboard" },
  { href: "/champions", label: "Champions" },
  { href: "/training", label: "Training" },
];

export function NavBar() {
  return (
    <nav className="bg-navy text-white">
      <div className="mx-auto flex max-w-5xl items-center gap-6 px-6 py-4">
        <span className="font-semibold tracking-tight">Clarity</span>
        {LINKS.map((link) => (
          <Link key={link.href} href={link.href} className="text-sm text-white/80 hover:text-white">
            {link.label}
          </Link>
        ))}
      </div>
    </nav>
  );
}
```

```typescript
// frontend/components/layout/DevPlayerBanner.tsx
import { DEV_PLAYER_ID } from "@/lib/dev-player";

/**
 * Phase 18 replaces X-Player-Id with real JWT auth. Until then this banner keeps the
 * placeholder mechanism visible rather than letting it silently pass as "real" auth.
 */
export function DevPlayerBanner() {
  return (
    <div className="bg-accent-blue/10 px-6 py-2 text-xs text-primary-blue">
      Dev mode — acting as placeholder player <code>{DEV_PLAYER_ID}</code> (X-Player-Id header,
      no real authentication yet).
    </div>
  );
}
```

```typescript
// frontend/app/layout.tsx
import type { Metadata } from "next";
import "./globals.css";
import { NavBar } from "@/components/layout/NavBar";
import { DevPlayerBanner } from "@/components/layout/DevPlayerBanner";

export const metadata: Metadata = {
  title: "Clarity",
  description: "Decision-quality coaching for League of Legends jungle players.",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body className="min-h-screen font-sans antialiased">
        <NavBar />
        <DevPlayerBanner />
        <main className="mx-auto max-w-5xl px-6 py-8">{children}</main>
      </body>
    </html>
  );
}
```

```typescript
// frontend/app/page.tsx
import { redirect } from "next/navigation";

export default function RootPage() {
  redirect("/dashboard");
}
```

- [ ] **Step 5: Verify the scaffold boots**

Run: `cd frontend && npm run dev` (in background), then request `http://localhost:3000/dashboard` (it will 404/error until Task 3 exists — that's expected). Confirm the process starts with no build errors, then stop it. Run: `cd frontend && npm run lint` — expect it to pass on the generated + edited files.

- [ ] **Step 6: Commit**

```bash
git add frontend/
git commit -m "feat(frontend): scaffold Next.js 15 app with brand theme and layout shell"
```

---

### Task 2: Typed API client, dev-player header, CORS-avoiding proxy

**Files:**
- Create: `frontend/lib/dev-player.ts`
- Create: `frontend/lib/api-client.ts`
- Create: `frontend/lib/api-client.test.ts`
- Create: `frontend/next.config.ts` (overwrite the generated one)
- Create: `frontend/lib/format.ts`

**Interfaces:**
- Produces: `apiFetch<T>(path: string, init?: RequestInit): Promise<T>` — every data hook in Task 3 onward calls this, never raw `fetch`.
- Produces: every `*Response`/`*Request` TypeScript type listed below — exact field names/types, read from `src/Clarity.Contracts/**/*.cs`.
- Produces: `DEV_PLAYER_ID: string`.
- Produces: `formatPercent(value: number): string`, `formatDate(iso: string): string` from `lib/format.ts`.

- [ ] **Step 1: `next.config.ts` — proxy `/api/v1/*` to the real API**

```typescript
// frontend/next.config.ts
import type { NextConfig } from "next";

// The real API (src/Clarity.Api/Program.cs) sets no CORS headers. Rather than requiring a
// backend change this phase, the browser only ever calls same-origin `/api/v1/*`, which this
// rewrite forwards server-side to the real API — no CORS involved at any point.
const API_ORIGIN = process.env.CLARITY_API_ORIGIN ?? "http://localhost:8080";

const nextConfig: NextConfig = {
  async rewrites() {
    return [{ source: "/api/v1/:path*", destination: `${API_ORIGIN}/api/v1/:path*` }];
  },
};

export default nextConfig;
```

- [ ] **Step 2: `lib/dev-player.ts`**

```typescript
// frontend/lib/dev-player.ts

/**
 * Placeholder for Phase 18's real JWT auth. `ClarityControllerBase` (src/Clarity.Api/Controllers)
 * accepts any GUID in X-Player-Id as the caller's identity — this is that GUID, fixed so dev/E2E
 * runs are reproducible. NOT production-safe; every call site importing this must be revisited
 * in Phase 18.
 */
export const DEV_PLAYER_ID = "11111111-1111-1111-1111-111111111111";
```

- [ ] **Step 3: `lib/api-client.ts`**

```typescript
// frontend/lib/api-client.ts
import { DEV_PLAYER_ID } from "@/lib/dev-player";

// ---- GET /api/v1/player/profile — Clarity.Contracts/Player/PlayerProfileResponse.cs ----
export interface PlayerProfileResponse {
  isAvailable: boolean;
  unavailableReason: string | null;
  winRate: number | null;
  averageKda: number | null;
  averageCsPerMinute: number | null;
  averageGoldPerMinute: number | null;
  averageXpPerMinute: number | null;
  aggression: number | null;
  riskTolerance: number | null;
  lastUpdatedAtUtc: string | null;
}

// ---- GET /api/v1/player/patterns — Clarity.Contracts/Player/PatternsResponse.cs ----
export type PatternTrend = "Increasing" | "Stable" | "Decreasing";
export type MetricClassification = "Deterministic" | "Estimated" | "Inferred" | "AiInterpreted" | "Unavailable";

export interface RootCauseResponse {
  causeDescription: string;
  classification: MetricClassification;
  confidence: number;
}

export interface PreventionRuleResponse {
  id: string;
  description: string;
  isActive: boolean;
  createdAtUtc: string;
}

export interface PatternResponse {
  id: string;
  taxonomyCode: string; // ErrorTaxonomyCode member, e.g. "GankError"
  occurrences: number;
  gamesAffected: number;
  gamesSampled: number;
  trend: PatternTrend;
  impact: number;
  rootCause: RootCauseResponse | null;
  preventionRule: PreventionRuleResponse | null;
}

export interface PatternsResponse {
  isAvailable: boolean;
  unavailableReason: string | null;
  gamesSampled: number | null;
  minimumRequired: number | null;
  patterns: PatternResponse[] | null;
}

// ---- GET /api/v1/player/strengths — Clarity.Contracts/Player/StrengthsResponse.cs ----
export interface StrengthPatternResponse {
  category: string;
  occurrences: number;
  gamesAffected: number;
  gamesSampled: number;
  trend: PatternTrend;
  impact: number;
}

export interface StrengthsResponse {
  isAvailable: boolean;
  unavailableReason: string | null;
  gamesSampled: number | null;
  minimumRequired: number | null;
  strengths: StrengthPatternResponse[] | null;
}

// ---- GET /api/v1/training/current, POST /api/v1/training/goals — Clarity.Contracts/Training/TrainingResponses.cs ----
export interface PatternSnapshotResponse {
  taxonomyCode: string;
  trend: PatternTrend;
  impact: number;
  occurrences: number;
}

export interface TrainingGoalResponse {
  id: string;
  description: string;
  targetMetricDescription: string;
  isAchieved: boolean;
  createdAtUtc: string;
  achievedAtUtc: string | null;
  currentPatternSnapshot: PatternSnapshotResponse | null;
}

export interface CreateTrainingGoalRequest {
  preventionRuleId: string;
}

// ---- GET /api/v1/matches, GET /api/v1/matches/{id} — Clarity.Contracts/Matches/MatchResponses.cs ----
export interface MatchSummaryResponse {
  matchId: string;
  riotMatchId: string;
  gameStartUtc: string;
  durationSeconds: number;
  queueId: number;
  championId: number;
  role: string;
  win: boolean;
}

export interface MatchDetailResponse {
  matchId: string;
  riotMatchId: string;
  gameVersion: string;
  gameStartUtc: string;
  durationSeconds: number;
  queueId: number;
  participantId: string;
  championId: number;
  teamId: number;
  role: string;
  win: boolean;
}

// ---- GET /api/v1/matches/{id}/timeline — Clarity.Contracts/Matches/TimelineResponse.cs ----
export interface ParticipantFrameResponse {
  timestamp: number;
  currentGold: number;
  totalGold: number;
  level: number;
  xp: number;
  minionsKilled: number;
  jungleMinionsKilled: number;
}

export interface ParticipantFrameSeriesResponse {
  participantId: number;
  championId: number;
  championName: string;
  teamId: number;
  teamPosition: string;
  frames: ParticipantFrameResponse[];
}

/** Details' keys/shape vary per `type` (Clarity.Analysis.GameState.Models.Events subtypes) — see
 * MatchTimeline.tsx's TIMELINE_EVENT_LABELS for the handful of `type` values this UI renders. */
export interface TimelineEventResponse {
  timestamp: number;
  type: string;
  details: Record<string, unknown>;
}

export interface TimelineResponse {
  isAvailable: boolean;
  unavailableReason: string | null;
  engineVersion: string | null;
  participantFrameSeries: ParticipantFrameSeriesResponse[] | null;
  events: TimelineEventResponse[] | null;
}

// ---- GET /api/v1/matches/{id}/decisions — Clarity.Contracts/Matches/DecisionPointResponse.cs ----
export type DecisionQualityLevel = "Critical" | "Bad" | "Questionable" | "Neutral" | "Good" | "Excellent";
export type ErrorSeverity = "High" | "Medium" | "Low";

export interface ActionResponse {
  description: string;
  timestampMs: number;
}

export interface AlternativeResponse {
  description: string;
  counterfactualValue: number;
  confidence: number;
}

export interface DecisionErrorResponse {
  taxonomyCode: string; // ErrorTaxonomyCode member, e.g. "GankError"
  severity: ErrorSeverity;
  probableCause: string | null;
  confidence: number;
}

export interface DecisionStrengthResponse {
  category: string;
  confidence: number;
}

export interface DecisionPointResponse {
  id: string;
  timestampMs: number;
  type: string; // DecisionPointType member, e.g. "Gank"
  observableScore: number;
  observableScoreConfidence: number;
  trueStateScore: number;
  trueStateScoreConfidence: number;
  qualityLevel: DecisionQualityLevel;
  qualityConfidence: number;
  action: ActionResponse | null;
  alternatives: AlternativeResponse[];
  errors: DecisionErrorResponse[];
  strengths: DecisionStrengthResponse[];
}

// ---- GET /api/v1/matches/{id}/insights — Clarity.Contracts/Matches/InsightResponse.cs ----
export interface InsightResponse {
  id: string;
  summary: string;
  classification: MetricClassification;
  confidence: number;
  createdAtUtc: string;
}

// ---- GET /api/v1/champions/recommendations — Clarity.Contracts/Champions/ChampionRecommendationResponse.cs ----
export type ChampionFitBucket = "BestFit" | "Potential" | "Challenge" | "Avoid";

export interface ChampionRecommendationResponse {
  championId: number;
  championName: string;
  bucket: ChampionFitBucket;
  fitScore: number;
  fitScoreConfidence: number;
  metaStrengthScore: number;
  metaStrengthScoreConfidence: number;
  reason: string;
  generatedAtUtc: string;
}

/** Thrown by `apiFetch` for any non-2xx response so callers/SWR can distinguish "no data" from "request failed". */
export class ApiError extends Error {
  constructor(
    public readonly status: number,
    message: string,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(path, {
    ...init,
    headers: {
      "X-Player-Id": DEV_PLAYER_ID,
      ...(init?.body ? { "Content-Type": "application/json" } : {}),
      ...init?.headers,
    },
  });

  if (!response.ok) {
    throw new ApiError(response.status, `${init?.method ?? "GET"} ${path} failed with ${response.status}`);
  }

  return (await response.json()) as T;
}

export const api = {
  getPlayerProfile: () => apiFetch<PlayerProfileResponse>("/api/v1/player/profile"),
  getPatterns: () => apiFetch<PatternsResponse>("/api/v1/player/patterns"),
  getStrengths: () => apiFetch<StrengthsResponse>("/api/v1/player/strengths"),
  getTrainingCurrent: () => apiFetch<TrainingGoalResponse[]>("/api/v1/training/current"),
  createTrainingGoal: (request: CreateTrainingGoalRequest) =>
    apiFetch<TrainingGoalResponse>("/api/v1/training/goals", { method: "POST", body: JSON.stringify(request) }),
  getMatches: () => apiFetch<MatchSummaryResponse[]>("/api/v1/matches"),
  getMatch: (id: string) => apiFetch<MatchDetailResponse>(`/api/v1/matches/${id}`),
  getTimeline: (id: string) => apiFetch<TimelineResponse>(`/api/v1/matches/${id}/timeline`),
  getDecisions: (id: string) => apiFetch<DecisionPointResponse[]>(`/api/v1/matches/${id}/decisions`),
  getInsights: (id: string) => apiFetch<InsightResponse[]>(`/api/v1/matches/${id}/insights`),
  getChampionRecommendations: () => apiFetch<ChampionRecommendationResponse[]>("/api/v1/champions/recommendations"),
};
```

- [ ] **Step 4: `lib/format.ts`**

```typescript
// frontend/lib/format.ts
export function formatPercent(value: number): string {
  return `${(value * 100).toFixed(0)}%`;
}

export function formatDate(iso: string): string {
  return new Date(iso).toLocaleDateString(undefined, { year: "numeric", month: "short", day: "numeric" });
}

export function formatMmSs(timestampMs: number): string {
  const totalSeconds = Math.floor(timestampMs / 1000);
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return `${minutes}:${seconds.toString().padStart(2, "0")}`;
}
```

- [ ] **Step 5: Write the failing test for `apiFetch`**

```typescript
// frontend/lib/api-client.test.ts
import { describe, expect, it, vi, beforeEach } from "vitest";
import { apiFetch, ApiError, DEV_PLAYER_ID } from "@/lib/api-client";

describe("apiFetch", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  it("sends the dev-mode X-Player-Id header and returns parsed JSON", async () => {
    const mockResponse = new Response(JSON.stringify({ ok: true }), { status: 200 });
    vi.mocked(fetch).mockResolvedValueOnce(mockResponse);

    const result = await apiFetch<{ ok: boolean }>("/api/v1/player/profile");

    expect(result).toEqual({ ok: true });
    const [, init] = vi.mocked(fetch).mock.calls[0];
    expect((init?.headers as Record<string, string>)["X-Player-Id"]).toBe(DEV_PLAYER_ID);
  });

  it("throws ApiError with the status code on a non-2xx response", async () => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response("", { status: 404 }));

    await expect(apiFetch("/api/v1/matches/does-not-exist")).rejects.toMatchObject(
      new ApiError(404, "GET /api/v1/matches/does-not-exist failed with 404"),
    );
  });
});
```

- [ ] **Step 6: Install Vitest + React Testing Library and configure**

```bash
cd frontend && npm install -D vitest @vitejs/plugin-react jsdom @testing-library/react @testing-library/jest-dom
```

```typescript
// frontend/vitest.config.ts
import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";
import path from "node:path";

export default defineConfig({
  plugins: [react()],
  test: {
    environment: "jsdom",
    setupFiles: ["./vitest.setup.ts"],
    globals: true,
  },
  resolve: {
    alias: { "@": path.resolve(__dirname, ".") },
  },
});
```

```typescript
// frontend/vitest.setup.ts
import "@testing-library/jest-dom/vitest";
```

Add to `frontend/package.json` `"scripts"`: `"test": "vitest run"`.

- [ ] **Step 7: Run the test and confirm it passes**

Run: `cd frontend && npm run test`
Expected: both `api-client.test.ts` cases PASS.

- [ ] **Step 8: Commit**

```bash
git add frontend/
git commit -m "feat(frontend): typed API client, CORS-avoiding rewrite proxy, dev-player header"
```

---

### Task 3: Dashboard page

**Files:**
- Create: `frontend/components/dashboard/StatCard.tsx`
- Create: `frontend/components/dashboard/StatCard.test.tsx`
- Create: `frontend/components/dashboard/InsufficientDataNotice.tsx`
- Create: `frontend/app/dashboard/page.tsx`

**Interfaces:**
- Consumes: `api.getPlayerProfile`, `api.getPatterns`, `api.getStrengths`, `api.getTrainingCurrent` from Task 2's `lib/api-client.ts`.
- Produces: `<StatCard label, value, unavailableReason?>` used again by Task 6/7.

- [ ] **Step 1: Write the failing tests for `StatCard`**

```typescript
// frontend/components/dashboard/StatCard.test.tsx
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { StatCard } from "./StatCard";

describe("StatCard", () => {
  it("renders a label and value when available", () => {
    render(<StatCard label="Winrate" value="54%" />);
    expect(screen.getByText("Winrate")).toBeInTheDocument();
    expect(screen.getByText("54%")).toBeInTheDocument();
  });

  it("renders an explicit unavailable state instead of a blank value", () => {
    render(<StatCard label="Decision quality" value={null} unavailableReason="not yet available from the API" />);
    expect(screen.getByText("Decision quality")).toBeInTheDocument();
    expect(screen.getByText(/not yet available from the API/)).toBeInTheDocument();
  });
});
```

- [ ] **Step 2: Run it and confirm it fails**

Run: `cd frontend && npm run test -- StatCard`
Expected: FAIL — `Cannot find module './StatCard'`.

- [ ] **Step 3: Implement `StatCard`**

```typescript
// frontend/components/dashboard/StatCard.tsx
interface StatCardProps {
  label: string;
  value: string | null;
  unavailableReason?: string;
}

export function StatCard({ label, value, unavailableReason }: StatCardProps) {
  return (
    <div className="rounded-lg border border-primary-blue/10 bg-surface p-4 shadow-sm">
      <div className="text-sm text-primary-blue/70">{label}</div>
      {value !== null ? (
        <div className="mt-1 text-2xl font-semibold text-navy tabular-nums">{value}</div>
      ) : (
        <div className="mt-1 text-sm text-primary-blue/50">{unavailableReason ?? "Not available"}</div>
      )}
    </div>
  );
}
```

- [ ] **Step 4: Run the test and confirm it passes**

Run: `cd frontend && npm run test -- StatCard`
Expected: PASS.

- [ ] **Step 5: `InsufficientDataNotice`**

```typescript
// frontend/components/dashboard/InsufficientDataNotice.tsx
interface InsufficientDataNoticeProps {
  gamesSampled: number;
  minimumRequired: number;
  what: string;
}

/** Spec-required edge case: "not enough matches analyzed yet" must be an explicit state, never a blank/broken chart. */
export function InsufficientDataNotice({ gamesSampled, minimumRequired, what }: InsufficientDataNoticeProps) {
  return (
    <div className="rounded-lg border border-dashed border-primary-blue/30 bg-surface p-4 text-sm text-primary-blue/70">
      Not enough matches analyzed yet for {what} — {gamesSampled} of {minimumRequired} matches analyzed.
    </div>
  );
}
```

- [ ] **Step 6: Build the dashboard page**

```typescript
// frontend/app/dashboard/page.tsx
"use client";

import useSWR from "swr";
import { api } from "@/lib/api-client";
import { StatCard } from "@/components/dashboard/StatCard";
import { InsufficientDataNotice } from "@/components/dashboard/InsufficientDataNotice";
import { formatPercent } from "@/lib/format";

export default function DashboardPage() {
  const profile = useSWR("player-profile", api.getPlayerProfile);
  const patterns = useSWR("patterns", api.getPatterns);
  const strengths = useSWR("strengths", api.getStrengths);
  const training = useSWR("training-current", api.getTrainingCurrent);

  if (profile.error || patterns.error || strengths.error || training.error) {
    return <p className="text-severity-high">Could not load your dashboard right now. Please try again shortly.</p>;
  }

  if (!profile.data || !patterns.data || !strengths.data || !training.data) {
    return <p className="text-primary-blue/60">Loading dashboard…</p>;
  }

  const topPattern = patterns.data.isAvailable ? patterns.data.patterns?.[0] : undefined;
  const topStrength = strengths.data.isAvailable ? strengths.data.strengths?.[0] : undefined;
  const currentFocus = training.data[0];

  return (
    <div className="space-y-6">
      <h1 className="text-xl font-semibold text-navy">Dashboard</h1>

      <div className="grid grid-cols-2 gap-4 sm:grid-cols-3">
        <StatCard
          label="Winrate"
          value={profile.data.isAvailable && profile.data.winRate !== null ? formatPercent(profile.data.winRate) : null}
          unavailableReason={profile.data.unavailableReason ?? undefined}
        />
        {/* No backend aggregate exists for this yet — see plan's research notes. Disclosed to the
            product owner rather than fabricated client-side or silently dropped. */}
        <StatCard label="Decision quality" value={null} unavailableReason="not yet available from the API" />
        <StatCard label="Top strength" value={topStrength?.category ?? null} unavailableReason="not enough data yet" />
        <StatCard
          label="Top weakness"
          value={topPattern?.taxonomyCode ?? null}
          unavailableReason="not enough data yet"
        />
        <StatCard
          label="Current focus"
          value={currentFocus?.targetMetricDescription ?? null}
          unavailableReason="no active training goal"
        />
        <StatCard
          label="Most improved"
          value={
            currentFocus?.currentPatternSnapshot?.trend === "Decreasing" ? currentFocus.targetMetricDescription : null
          }
          unavailableReason="no improving pattern yet"
        />
      </div>

      {!patterns.data.isAvailable && (
        <InsufficientDataNotice
          what="recurring patterns"
          gamesSampled={patterns.data.gamesSampled ?? 0}
          minimumRequired={patterns.data.minimumRequired ?? 10}
        />
      )}
      {topPattern && (
        <div className="rounded-lg border border-primary-blue/10 bg-surface p-4">
          <h2 className="text-sm font-medium text-primary-blue">Recurring pattern</h2>
          <p className="mt-1 text-navy">
            {topPattern.taxonomyCode} — {topPattern.occurrences} times across {topPattern.gamesAffected} of{" "}
            {topPattern.gamesSampled} games ({topPattern.trend}).
          </p>
        </div>
      )}
    </div>
  );
}
```

- [ ] **Step 7: Verify the dashboard renders against a running stack**

Run `docker compose -f infrastructure/docker-compose.yml up -d postgres redis api` and `cd frontend && npm run dev`, then load `http://localhost:3000/dashboard` in a browser. Expect either populated stats or the insufficient-data/unavailable states (Task 9 seeds real data — before that, expect every card to show its unavailable state, and confirm none of them render blank/crash). Stop both processes afterward.

- [ ] **Step 8: Commit**

```bash
git add frontend/
git commit -m "feat(frontend): dashboard page with explicit unavailable/insufficient-data states"
```

---

### Task 4: Champions page

**Files:**
- Create: `frontend/components/champions/ChampionBucketSection.tsx`
- Create: `frontend/components/champions/ChampionBucketSection.test.tsx`
- Create: `frontend/app/champions/page.tsx`

**Interfaces:**
- Consumes: `api.getChampionRecommendations` (Task 2), `ChampionRecommendationResponse`, `ChampionFitBucket`.
- Produces: `<ChampionBucketSection bucket, label, recommendations>`.

- [ ] **Step 1: Write the failing tests**

```typescript
// frontend/components/champions/ChampionBucketSection.test.tsx
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ChampionBucketSection } from "./ChampionBucketSection";
import type { ChampionRecommendationResponse } from "@/lib/api-client";

const recommendation: ChampionRecommendationResponse = {
  championId: 64,
  championName: "Lee Sin",
  bucket: "BestFit",
  fitScore: 0.82,
  fitScoreConfidence: 1,
  metaStrengthScore: 0.6,
  metaStrengthScoreConfidence: 1,
  reason: "Aggressive early-game skirmishing matches your tracked style profile.",
  generatedAtUtc: "2026-08-20T00:00:00Z",
};

describe("ChampionBucketSection", () => {
  it("renders every recommendation's champion name and why/what-to-improve prose", () => {
    render(<ChampionBucketSection bucket="BestFit" label="BEST FIT" recommendations={[recommendation]} />);
    expect(screen.getByText("BEST FIT")).toBeInTheDocument();
    expect(screen.getByText("Lee Sin")).toBeInTheDocument();
    expect(screen.getByText(/Aggressive early-game skirmishing/)).toBeInTheDocument();
  });

  it("renders an explicit empty state instead of an empty section", () => {
    render(<ChampionBucketSection bucket="Avoid" label="AVOID" recommendations={[]} />);
    expect(screen.getByText("AVOID")).toBeInTheDocument();
    expect(screen.getByText(/No recommendations in this bucket yet/)).toBeInTheDocument();
  });
});
```

- [ ] **Step 2: Run it and confirm it fails**

Run: `cd frontend && npm run test -- ChampionBucketSection`
Expected: FAIL — module not found.

- [ ] **Step 3: Implement `ChampionBucketSection`**

```typescript
// frontend/components/champions/ChampionBucketSection.tsx
import type { ChampionFitBucket, ChampionRecommendationResponse } from "@/lib/api-client";

interface ChampionBucketSectionProps {
  bucket: ChampionFitBucket;
  label: string;
  recommendations: ChampionRecommendationResponse[];
}

export function ChampionBucketSection({ label, recommendations }: ChampionBucketSectionProps) {
  return (
    <section className="rounded-lg border border-primary-blue/10 bg-surface p-4">
      <h2 className="text-sm font-semibold tracking-wide text-primary-blue">{label}</h2>
      {recommendations.length === 0 ? (
        <p className="mt-2 text-sm text-primary-blue/50">No recommendations in this bucket yet.</p>
      ) : (
        <ul className="mt-2 space-y-3">
          {recommendations.map((rec) => (
            <li key={rec.championId} className="border-t border-primary-blue/5 pt-3 first:border-t-0 first:pt-0">
              <div className="font-medium text-navy">{rec.championName}</div>
              {/* "why"/"what to improve" prose composed client-side from structured fields only —
                  never an AI Coach call, per the phase's explicit constraint. */}
              <p className="mt-1 text-sm text-primary-blue/80">{rec.reason}</p>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
```

- [ ] **Step 4: Run the test and confirm it passes**

Run: `cd frontend && npm run test -- ChampionBucketSection`
Expected: PASS.

- [ ] **Step 5: Build the champions page**

```typescript
// frontend/app/champions/page.tsx
"use client";

import useSWR from "swr";
import { api } from "@/lib/api-client";
import { ChampionBucketSection } from "@/components/champions/ChampionBucketSection";
import type { ChampionFitBucket } from "@/lib/api-client";

const BUCKETS: { bucket: ChampionFitBucket; label: string }[] = [
  { bucket: "BestFit", label: "BEST FIT" },
  { bucket: "Potential", label: "POTENTIAL" },
  { bucket: "Challenge", label: "CHALLENGE" },
  { bucket: "Avoid", label: "AVOID" },
];

export default function ChampionsPage() {
  const { data, error } = useSWR("champion-recommendations", api.getChampionRecommendations);

  if (error) {
    return <p className="text-severity-high">Could not load champion recommendations right now.</p>;
  }

  if (!data) {
    return <p className="text-primary-blue/60">Loading champion recommendations…</p>;
  }

  return (
    <div className="space-y-6">
      <h1 className="text-xl font-semibold text-navy">Champion Advisor</h1>
      {data.length === 0 && (
        <p className="text-sm text-primary-blue/60">
          No champion recommendations yet — generation runs once enough matches are analyzed.
        </p>
      )}
      <div className="grid gap-4 sm:grid-cols-2">
        {BUCKETS.map(({ bucket, label }) => (
          <ChampionBucketSection
            key={bucket}
            bucket={bucket}
            label={label}
            recommendations={data.filter((rec) => rec.bucket === bucket)}
          />
        ))}
      </div>
    </div>
  );
}
```

- [ ] **Step 6: Commit**

```bash
git add frontend/
git commit -m "feat(frontend): champion advisor page with four always-rendered buckets"
```

---

### Task 5: Training page

**Files:**
- Create: `frontend/components/training/TrainingGoalCard.tsx`
- Create: `frontend/components/training/TrainingGoalCard.test.tsx`
- Create: `frontend/app/training/page.tsx`

**Interfaces:**
- Consumes: `api.getTrainingCurrent`, `api.createTrainingGoal` (Task 2).
- Produces: `<TrainingGoalCard goal, onAccept?>`.

- [ ] **Step 1: Write the failing tests**

```typescript
// frontend/components/training/TrainingGoalCard.test.tsx
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { TrainingGoalCard } from "./TrainingGoalCard";
import type { TrainingGoalResponse } from "@/lib/api-client";

const goal: TrainingGoalResponse = {
  id: "g1",
  description: "Check wave state before every gank.",
  targetMetricDescription: "Goal: reduce low-value ganks below 0.5/game.",
  isAchieved: false,
  createdAtUtc: "2026-08-01T00:00:00Z",
  achievedAtUtc: null,
  currentPatternSnapshot: { taxonomyCode: "GankError", trend: "Decreasing", impact: 0.4, occurrences: 6 },
};

describe("TrainingGoalCard", () => {
  it("renders the goal description, target metric, and current trend", () => {
    render(<TrainingGoalCard goal={goal} />);
    expect(screen.getByText(/Check wave state before every gank/)).toBeInTheDocument();
    expect(screen.getByText(/reduce low-value ganks below 0.5\/game/)).toBeInTheDocument();
    expect(screen.getByText(/Decreasing/)).toBeInTheDocument();
  });

  it("renders an explicit empty state when there is no active goal", () => {
    render(<TrainingGoalCard goal={null} />);
    expect(screen.getByText(/No active training goal/)).toBeInTheDocument();
  });
});
```

- [ ] **Step 2: Run it and confirm it fails**

Run: `cd frontend && npm run test -- TrainingGoalCard`
Expected: FAIL — module not found.

- [ ] **Step 3: Implement `TrainingGoalCard`**

```typescript
// frontend/components/training/TrainingGoalCard.tsx
import type { TrainingGoalResponse } from "@/lib/api-client";

interface TrainingGoalCardProps {
  goal: TrainingGoalResponse | null;
}

export function TrainingGoalCard({ goal }: TrainingGoalCardProps) {
  if (!goal) {
    return (
      <div className="rounded-lg border border-dashed border-primary-blue/30 bg-surface p-4 text-sm text-primary-blue/60">
        No active training goal yet — accept a proposed prevention rule from a recurring pattern to start one.
      </div>
    );
  }

  return (
    <div className="rounded-lg border border-primary-blue/10 bg-surface p-4">
      <p className="text-navy">{goal.description}</p>
      <p className="mt-1 text-sm text-primary-blue/70">{goal.targetMetricDescription}</p>
      {goal.currentPatternSnapshot && (
        <p className="mt-2 text-xs text-primary-blue/60">
          Current trend: {goal.currentPatternSnapshot.trend} ({goal.currentPatternSnapshot.occurrences} occurrences)
        </p>
      )}
    </div>
  );
}
```

- [ ] **Step 4: Run the test and confirm it passes**

Run: `cd frontend && npm run test -- TrainingGoalCard`
Expected: PASS.

- [ ] **Step 5: Build the training page**

`POST /api/v1/training/goals` needs a `preventionRuleId`, which only exists once a pattern already has one (`PatternResponse.preventionRule.id`). The accept action is offered from any pattern that has an inactive prevention rule and no training goal yet.

```typescript
// frontend/app/training/page.tsx
"use client";

import useSWR from "swr";
import { api } from "@/lib/api-client";
import { TrainingGoalCard } from "@/components/training/TrainingGoalCard";

export default function TrainingPage() {
  const training = useSWR("training-current", api.getTrainingCurrent);
  const patterns = useSWR("patterns", api.getPatterns);

  if (training.error || patterns.error) {
    return <p className="text-severity-high">Could not load training data right now.</p>;
  }

  if (!training.data || !patterns.data) {
    return <p className="text-primary-blue/60">Loading training…</p>;
  }

  const activeGoal = training.data[0] ?? null;
  const activeRuleIds = new Set(training.data.map((g) => g.description));
  const proposable = (patterns.data.patterns ?? []).filter(
    (p) => p.preventionRule?.isActive === false && !activeRuleIds.has(p.preventionRule.description),
  );

  async function accept(preventionRuleId: string) {
    await api.createTrainingGoal({ preventionRuleId });
    await training.mutate();
  }

  return (
    <div className="space-y-6">
      <h1 className="text-xl font-semibold text-navy">Training</h1>
      <TrainingGoalCard goal={activeGoal} />

      {proposable.length > 0 && (
        <div className="space-y-2">
          <h2 className="text-sm font-medium text-primary-blue">Proposed prevention rules</h2>
          {proposable.map((pattern) => (
            <div key={pattern.id} className="flex items-center justify-between rounded-lg border border-primary-blue/10 bg-surface p-4">
              <p className="text-sm text-navy">{pattern.preventionRule?.description}</p>
              <button
                type="button"
                onClick={() => pattern.preventionRule && accept(pattern.preventionRule.id)}
                className="rounded bg-primary-blue px-3 py-1.5 text-sm text-white hover:bg-navy"
              >
                Accept as goal
              </button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
```

- [ ] **Step 6: Commit**

```bash
git add frontend/
git commit -m "feat(frontend): training page with goal card and prevention-rule accept action"
```

---

### Task 6: Match report page (result, decision quality breakdown, strengths, errors, root causes)

**Files:**
- Create: `frontend/components/matches/DecisionQualityBreakdown.tsx`
- Create: `frontend/components/matches/DecisionQualityBreakdown.test.tsx`
- Create: `frontend/app/matches/[id]/page.tsx`

**Interfaces:**
- Consumes: `api.getMatch`, `api.getDecisions`, `api.getInsights` (Task 2).
- Produces: `<DecisionQualityBreakdown decisions>` — a grouped count by `qualityLevel`, consumed visually alongside Task 7's timeline on the same page.

- [ ] **Step 1: Write the failing test**

```typescript
// frontend/components/matches/DecisionQualityBreakdown.test.tsx
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { DecisionQualityBreakdown } from "./DecisionQualityBreakdown";
import type { DecisionPointResponse } from "@/lib/api-client";

function decision(qualityLevel: DecisionPointResponse["qualityLevel"]): DecisionPointResponse {
  return {
    id: qualityLevel,
    timestampMs: 0,
    type: "Gank",
    observableScore: 0.5,
    observableScoreConfidence: 0.8,
    trueStateScore: 0.5,
    trueStateScoreConfidence: 0.8,
    qualityLevel,
    qualityConfidence: 0.8,
    action: null,
    alternatives: [],
    errors: [],
    strengths: [],
  };
}

describe("DecisionQualityBreakdown", () => {
  it("counts decisions per quality level", () => {
    render(<DecisionQualityBreakdown decisions={[decision("Good"), decision("Good"), decision("Bad")]} />);
    expect(screen.getByText("Good")).toBeInTheDocument();
    expect(screen.getByText("2")).toBeInTheDocument();
    expect(screen.getByText("Bad")).toBeInTheDocument();
    expect(screen.getByText("1")).toBeInTheDocument();
  });

  it("renders an explicit empty state with no decisions", () => {
    render(<DecisionQualityBreakdown decisions={[]} />);
    expect(screen.getByText(/No decision points recorded/)).toBeInTheDocument();
  });
});
```

- [ ] **Step 2: Run it and confirm it fails**

Run: `cd frontend && npm run test -- DecisionQualityBreakdown`
Expected: FAIL — module not found.

- [ ] **Step 3: Implement `DecisionQualityBreakdown`**

```typescript
// frontend/components/matches/DecisionQualityBreakdown.tsx
import type { DecisionPointResponse, DecisionQualityLevel } from "@/lib/api-client";

const LEVELS: DecisionQualityLevel[] = ["Excellent", "Good", "Neutral", "Questionable", "Bad", "Critical"];

interface DecisionQualityBreakdownProps {
  decisions: DecisionPointResponse[];
}

export function DecisionQualityBreakdown({ decisions }: DecisionQualityBreakdownProps) {
  if (decisions.length === 0) {
    return <p className="text-sm text-primary-blue/60">No decision points recorded for this match.</p>;
  }

  const counts = new Map<DecisionQualityLevel, number>();
  for (const decision of decisions) {
    counts.set(decision.qualityLevel, (counts.get(decision.qualityLevel) ?? 0) + 1);
  }

  return (
    <div className="grid grid-cols-3 gap-2 sm:grid-cols-6">
      {LEVELS.filter((level) => counts.has(level)).map((level) => (
        <div key={level} className="rounded border border-primary-blue/10 bg-surface p-2 text-center">
          <div className="text-xs text-primary-blue/70">{level}</div>
          <div className="text-lg font-semibold tabular-nums text-navy">{counts.get(level)}</div>
        </div>
      ))}
    </div>
  );
}
```

- [ ] **Step 4: Run the test and confirm it passes**

Run: `cd frontend && npm run test -- DecisionQualityBreakdown`
Expected: PASS.

- [ ] **Step 5: Build the match report page (timeline embedded in Task 7)**

```typescript
// frontend/app/matches/[id]/page.tsx
"use client";

import { use, useState } from "react";
import useSWR from "swr";
import { api } from "@/lib/api-client";
import { DecisionQualityBreakdown } from "@/components/matches/DecisionQualityBreakdown";
import { MatchTimeline } from "@/components/matches/MatchTimeline";
import { ReplayButton } from "@/components/matches/ReplayButton";
import { formatDate } from "@/lib/format";

export default function MatchReportPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  const match = useSWR(["match", id], () => api.getMatch(id));
  const decisions = useSWR(["decisions", id], () => api.getDecisions(id));
  const insights = useSWR(["insights", id], () => api.getInsights(id));
  const timeline = useSWR(["timeline", id], () => api.getTimeline(id));
  const [highlightedDecisionId, setHighlightedDecisionId] = useState<string | null>(null);

  if (match.error) {
    return <p className="text-severity-high">Match not found, or you weren&apos;t a participant in it.</p>;
  }

  if (!match.data || !decisions.data || !insights.data || !timeline.data) {
    return <p className="text-primary-blue/60">Loading match report…</p>;
  }

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-xl font-semibold text-navy">
            {match.data.win ? "Victory" : "Defeat"} — {formatDate(match.data.gameStartUtc)}
          </h1>
          <p className="text-sm text-primary-blue/70">
            Champion {match.data.championId} · {match.data.role} · {Math.round(match.data.durationSeconds / 60)} min
          </p>
        </div>
        <ReplayButton matchId={id} />
      </div>

      <section>
        <h2 className="text-sm font-medium text-primary-blue">Decision quality breakdown</h2>
        <div className="mt-2">
          <DecisionQualityBreakdown decisions={decisions.data} />
        </div>
      </section>

      {timeline.data.isAvailable ? (
        <section>
          <h2 className="text-sm font-medium text-primary-blue">Timeline</h2>
          <MatchTimeline
            events={timeline.data.events ?? []}
            decisions={decisions.data}
            durationSeconds={match.data.durationSeconds}
            onEventSelect={setHighlightedDecisionId}
          />
        </section>
      ) : (
        <p className="text-sm text-primary-blue/60">{timeline.data.unavailableReason}</p>
      )}

      <section className="space-y-2">
        <h2 className="text-sm font-medium text-primary-blue">Decisions</h2>
        {decisions.data.map((decision) => (
          <div
            key={decision.id}
            id={`decision-${decision.id}`}
            className={`rounded-lg border p-4 transition-colors ${
              highlightedDecisionId === decision.id
                ? "border-accent-blue bg-accent-blue/10"
                : "border-primary-blue/10 bg-surface"
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="font-medium text-navy">{decision.type}</span>
              <span className="text-sm text-primary-blue/70">{decision.qualityLevel}</span>
            </div>
            {decision.errors.map((error, index) => (
              <p key={index} className="mt-1 text-sm text-severity-high">
                {error.taxonomyCode}
                {error.probableCause ? ` — ${error.probableCause}` : ""}
              </p>
            ))}
            {decision.strengths.map((strength, index) => (
              <p key={index} className="mt-1 text-sm text-severity-low">
                {strength.category}
              </p>
            ))}
          </div>
        ))}
      </section>

      <section className="space-y-2">
        <h2 className="text-sm font-medium text-primary-blue">Key moments</h2>
        {insights.data.length === 0 ? (
          <p className="text-sm text-primary-blue/60">No additional insights recorded for this match.</p>
        ) : (
          insights.data.map((insight) => (
            <p key={insight.id} className="text-sm text-navy">
              {insight.summary}
            </p>
          ))
        )}
      </section>
    </div>
  );
}
```

- [ ] **Step 6: Commit**

```bash
git add frontend/
git commit -m "feat(frontend): match report page with decision quality breakdown and insights"
```

(`MatchTimeline` and `ReplayButton` are imported here but implemented in Tasks 7–8; the page will not compile standalone until those land — acceptable within one phase's task sequence, same as any multi-file feature. Task 7's Step 1 is the next step taken.)

---

### Task 7: Interactive timeline component (embedded, click-to-jump)

**Files:**
- Create: `frontend/components/matches/MatchTimeline.tsx`
- Create: `frontend/components/matches/MatchTimeline.test.tsx`

**Interfaces:**
- Consumes: `TimelineEventResponse[]`, `DecisionPointResponse[]` (Task 2).
- Produces: `<MatchTimeline events, decisions, durationSeconds, onEventSelect: (decisionId: string) => void>`.

Renders **both** raw timeline events (kills, objectives, wards — from `/timeline`) and decision points (ganks, recalls, errors, good decisions — from `/decisions`) on one merged, sorted time axis, since Riot's Timeline API has no event type for "recall" or "gank" — those only exist as `DecisionPoint.Type` values, confirmed by reading `src/Clarity.Domain/Enums/DecisionPointType.cs` and the `NormalizedGameEvent` subtypes under `src/Clarity.Analysis/GameState/Models/Events/`.

- [ ] **Step 1: Write the failing tests**

```typescript
// frontend/components/matches/MatchTimeline.test.tsx
import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { MatchTimeline } from "./MatchTimeline";
import type { DecisionPointResponse, TimelineEventResponse } from "@/lib/api-client";

const killEvent: TimelineEventResponse = {
  timestamp: 300000,
  type: "CHAMPION_KILL",
  details: { killerId: 5, victimId: 8, assistingParticipantIds: [], position: { x: 100, y: 100 }, bounty: 300, killStreakLength: 1 },
};

const gank: DecisionPointResponse = {
  id: "d1",
  timestampMs: 600000,
  type: "Gank",
  observableScore: 0.4,
  observableScoreConfidence: 0.7,
  trueStateScore: 0.3,
  trueStateScoreConfidence: 0.7,
  qualityLevel: "Bad",
  qualityConfidence: 0.7,
  action: null,
  alternatives: [],
  errors: [{ taxonomyCode: "GankError", severity: "Medium", probableCause: "No wave check.", confidence: 0.7 }],
  strengths: [],
};

describe("MatchTimeline", () => {
  it("renders both raw game events and decision points on the same axis, in time order", () => {
    render(<MatchTimeline events={[killEvent]} decisions={[gank]} durationSeconds={1200} onEventSelect={() => {}} />);
    const markers = screen.getAllByRole("button", { name: /./ });
    expect(markers[0]).toHaveTextContent("5:00");
    expect(markers[1]).toHaveTextContent("10:00");
  });

  it("calls onEventSelect with the decision id when a decision marker is clicked", () => {
    const onEventSelect = vi.fn();
    render(<MatchTimeline events={[]} decisions={[gank]} durationSeconds={1200} onEventSelect={onEventSelect} />);
    fireEvent.click(screen.getByRole("button", { name: /Gank/ }));
    expect(onEventSelect).toHaveBeenCalledWith("d1");
  });
});
```

- [ ] **Step 2: Run it and confirm it fails**

Run: `cd frontend && npm run test -- MatchTimeline`
Expected: FAIL — module not found.

- [ ] **Step 3: Implement `MatchTimeline`**

```typescript
// frontend/components/matches/MatchTimeline.tsx
import type { DecisionPointResponse, TimelineEventResponse } from "@/lib/api-client";
import { formatMmSs } from "@/lib/format";

const EVENT_LABELS: Record<string, string> = {
  CHAMPION_KILL: "Kill",
  ELITE_MONSTER_KILL: "Objective",
  WARD_PLACED: "Ward",
  WARD_KILLED: "Ward cleared",
  BUILDING_KILL: "Structure",
};

type TimelineMarker =
  | { kind: "event"; timestampMs: number; label: string }
  | { kind: "decision"; timestampMs: number; label: string; decisionId: string; hasError: boolean };

interface MatchTimelineProps {
  events: TimelineEventResponse[];
  decisions: DecisionPointResponse[];
  durationSeconds: number;
  onEventSelect: (decisionId: string) => void;
}

export function MatchTimeline({ events, decisions, durationSeconds, onEventSelect }: MatchTimelineProps) {
  const markers: TimelineMarker[] = [
    ...events.map(
      (event): TimelineMarker => ({
        kind: "event",
        timestampMs: event.timestamp,
        label: EVENT_LABELS[event.type] ?? event.type,
      }),
    ),
    ...decisions.map(
      (decision): TimelineMarker => ({
        kind: "decision",
        timestampMs: decision.timestampMs,
        label: decision.type,
        decisionId: decision.id,
        hasError: decision.errors.length > 0,
      }),
    ),
  ].sort((a, b) => a.timestampMs - b.timestampMs);

  return (
    <div className="overflow-x-auto rounded-lg border border-primary-blue/10 bg-surface p-4">
      <div className="relative h-2 rounded bg-primary-blue/10" style={{ minWidth: `${durationSeconds}px` }}>
        {markers.map((marker, index) => {
          const leftPercent = (marker.timestampMs / 1000 / durationSeconds) * 100;
          const isDecision = marker.kind === "decision";
          return (
            <button
              key={index}
              type="button"
              onClick={() => isDecision && onEventSelect(marker.decisionId)}
              style={{ left: `${leftPercent}%` }}
              className={`absolute -top-1 h-4 w-4 -translate-x-1/2 rounded-full border-2 border-surface text-[0px] hover:z-10 hover:text-xs hover:text-navy ${
                isDecision ? (marker.hasError ? "bg-severity-high" : "bg-accent-blue") : "bg-primary-blue/40"
              }`}
              title={`${formatMmSs(marker.timestampMs)} — ${marker.label}`}
            >
              {formatMmSs(marker.timestampMs)} — {marker.label}
            </button>
          );
        })}
      </div>
    </div>
  );
}
```

- [ ] **Step 4: Run the test and confirm it passes**

Run: `cd frontend && npm run test -- MatchTimeline`
Expected: PASS.

- [ ] **Step 5: Wire click-to-jump scroll behavior in the match report page**

Modify `frontend/app/matches/[id]/page.tsx`'s `setHighlightedDecisionId` call site — replace the bare `setHighlightedDecisionId` prop with a wrapper that also scrolls:

```typescript
// frontend/app/matches/[id]/page.tsx — replace the onEventSelect prop passed to MatchTimeline
onEventSelect={(decisionId) => {
  setHighlightedDecisionId(decisionId);
  document.getElementById(`decision-${decisionId}`)?.scrollIntoView({ behavior: "smooth", block: "center" });
}}
```

- [ ] **Step 6: Commit**

```bash
git add frontend/
git commit -m "feat(frontend): interactive match timeline merging game events and decision points"
```

---

### Task 8: Replay button, gated behind a not-yet-available signal

**Files:**
- Create: `frontend/components/matches/ReplayButton.tsx`
- Create: `frontend/components/matches/ReplayButton.test.tsx`

**Interfaces:**
- Produces: `<ReplayButton matchId>` — renders nothing until a real signal exists.

Phase 17 (Desktop Agent) is what will report a locally-available `.rofl` file. No such signal exists yet, so this component's "check" is a single, obviously-temporary constant to swap later — never a disabled/broken link shown to the user, per the phase's explicit instruction.

- [ ] **Step 1: Write the failing tests**

```typescript
// frontend/components/matches/ReplayButton.test.tsx
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ReplayButton } from "./ReplayButton";

describe("ReplayButton", () => {
  it("renders nothing when no local replay signal is available", () => {
    render(<ReplayButton matchId="m1" />);
    expect(screen.queryByRole("button", { name: /View in Replay/ })).not.toBeInTheDocument();
  });
});
```

- [ ] **Step 2: Run it and confirm it fails**

Run: `cd frontend && npm run test -- ReplayButton`
Expected: FAIL — module not found.

- [ ] **Step 3: Implement `ReplayButton`**

```typescript
// frontend/components/matches/ReplayButton.tsx
/**
 * Phase 17 (Desktop Agent) will report whether a local .rofl file matching this match exists.
 * Until that signal exists, this always returns false — the button is hidden entirely (never a
 * disabled/broken link), per the phase's explicit instruction. Swap this function's body for a
 * real desktop-agent check in Phase 17; no other file needs to change.
 */
function hasLocalReplayAvailable(_matchId: string): boolean {
  return false;
}

export function ReplayButton({ matchId }: { matchId: string }) {
  if (!hasLocalReplayAvailable(matchId)) {
    return null;
  }

  return (
    <button type="button" className="rounded bg-accent-blue px-3 py-1.5 text-sm text-white hover:bg-primary-blue">
      View in Replay
    </button>
  );
}
```

- [ ] **Step 4: Run the test and confirm it passes**

Run: `cd frontend && npm run test -- ReplayButton`
Expected: PASS.

- [ ] **Step 5: Run the full test suite**

Run: `cd frontend && npm run test`
Expected: every test file (api-client, StatCard, ChampionBucketSection, TrainingGoalCard, DecisionQualityBreakdown, MatchTimeline, ReplayButton) PASSES.

- [ ] **Step 6: Commit**

```bash
git add frontend/
git commit -m "feat(frontend): gate the replay button behind a not-yet-available desktop-agent signal"
```

---

### Task 9: E2E fixture data (direct-SQL seed, disclosed trade-off)

**Files:**
- Create: `frontend/e2e/fixtures/seed.sql`
- Create: `frontend/e2e/fixtures/seed.ts`

**Interfaces:**
- Produces: a `seed(connectionString: string): Promise<void>` function Task 10's Playwright global setup calls before the E2E spec runs.

This inserts one full realistic match (for `DEV_PLAYER_ID`, Task 2) directly into Postgres: a `Player`/`Account`/`Match`/`Participant`, a `reconstructed_timelines` row (kills + a dragon objective + a ward, as JSON, camelCase, matching `GameStateJsonOptions`), two `decision_points` (one `Gank`/`Bad` with a `GankError`, one `ObjectiveContest`/`Good` with a strength), one `insights` row, and one `Pattern`+`RootCause`+`PreventionRule` (left inactive — Task 10's spec doesn't exercise the accept flow) — deliberately **not** 10+ matches, so the dashboard's real "insufficient data" states (an explicit, spec-required edge case) get exercised by the same E2E run rather than needing separate mock-only coverage. One `ChampionRecommendation` row is seeded directly (bypassing the documented, out-of-scope generation gap) so the "BEST FIT" bucket has at least one real card for the E2E assertion; the other three buckets are expected to render their empty state.

- [ ] **Step 1: Write `seed.sql`**

```sql
-- frontend/e2e/fixtures/seed.sql
-- Direct-SQL E2E fixture (disclosed trade-off — see plan's research notes: no seeding mechanism
-- exists yet, and building one belongs to a backend phase, not this frontend-only one). Column
-- names read directly from src/Clarity.Persistence/Migrations/ClarityDbContextModelSnapshot.cs
-- and *Configuration.cs — re-verify against that file if this ever stops applying cleanly.

-- Idempotent: safe to re-run against a fresh or already-seeded database.
DELETE FROM champion."champion_recommendations" WHERE "player_profile_id" = '22222222-2222-2222-2222-222222222222';
DELETE FROM champion."champion_profiles" WHERE "champion_id" = 64;
DELETE FROM profile."training_goals" WHERE "player_id" = '11111111-1111-1111-1111-111111111111';
DELETE FROM profile."prevention_rules" WHERE "pattern_id" = '33333333-3333-3333-3333-333333333333';
DELETE FROM profile."root_causes" WHERE "pattern_id" = '33333333-3333-3333-3333-333333333333';
DELETE FROM profile."patterns" WHERE "id" = '33333333-3333-3333-3333-333333333333';
DELETE FROM profile."player_profiles" WHERE "id" = '22222222-2222-2222-2222-222222222222';
DELETE FROM analysis."insights" WHERE "match_id" = '44444444-4444-4444-4444-444444444444';
DELETE FROM analysis."strengths" WHERE "decision_point_id" IN ('55555555-5555-5555-5555-555555555551', '55555555-5555-5555-5555-555555555552');
DELETE FROM analysis."errors" WHERE "decision_point_id" IN ('55555555-5555-5555-5555-555555555551', '55555555-5555-5555-5555-555555555552');
DELETE FROM analysis."decisions" WHERE "decision_point_id" IN ('55555555-5555-5555-5555-555555555551', '55555555-5555-5555-5555-555555555552');
DELETE FROM analysis."decision_points" WHERE "id" IN ('55555555-5555-5555-5555-555555555551', '55555555-5555-5555-5555-555555555552');
DELETE FROM analysis."reconstructed_timelines" WHERE "match_id" = '44444444-4444-4444-4444-444444444444';
DELETE FROM ingestion."participants" WHERE "match_id" = '44444444-4444-4444-4444-444444444444';
DELETE FROM ingestion."matches" WHERE "id" = '44444444-4444-4444-4444-444444444444';
DELETE FROM ingestion."accounts" WHERE "player_id" = '11111111-1111-1111-1111-111111111111';
DELETE FROM ingestion."players" WHERE "id" = '11111111-1111-1111-1111-111111111111';

INSERT INTO ingestion."players" ("id", "display_name", "created_at_utc")
VALUES ('11111111-1111-1111-1111-111111111111', 'E2E Dev Player', now());

INSERT INTO ingestion."accounts" ("id", "player_id", "puuid", "region", "riot_game_name", "riot_tag_line", "summoner_level")
VALUES ('66666666-6666-6666-6666-666666666666', '11111111-1111-1111-1111-111111111111', 'e2e-puuid-001', 'euw1', 'E2EDev', 'EUW', 250);

INSERT INTO ingestion."matches" ("id", "riot_match_id", "game_version", "game_start_utc", "duration_seconds", "queue_id")
VALUES ('44444444-4444-4444-4444-444444444444', 'EUW1_E2E00000001', '14.16.1', now() - interval '2 hours', 1800, 420);

INSERT INTO ingestion."participants" ("id", "account_id", "champion_id", "match_id", "puuid", "role", "team_id", "win")
VALUES ('77777777-7777-7777-7777-777777777777', '66666666-6666-6666-6666-666666666666', 64, '44444444-4444-4444-4444-444444444444', 'e2e-puuid-001', 'Jungle', 100, false);

-- camelCase JSON, matching Clarity.Analysis.GameState.Json.GameStateJsonOptions (System.Text.Json,
-- JsonNamingPolicy.CamelCase) — see NormalizedGameEvent subtypes for the exact per-type fields.
INSERT INTO analysis."reconstructed_timelines" ("match_id", "computed_at_utc", "engine_version", "normalized_events_json", "participant_frames_json")
VALUES (
  '44444444-4444-4444-4444-444444444444',
  now(),
  'e2e-fixture-1.0.0',
  '[
    {"timestamp":300000,"type":"CHAMPION_KILL","killerId":5,"victimId":1,"assistingParticipantIds":[],"position":{"x":4500,"y":9200},"bounty":300,"killStreakLength":1},
    {"timestamp":870000,"type":"WARD_PLACED","wardType":"CONTROL_WARD","creatorId":1},
    {"timestamp":1080000,"type":"ELITE_MONSTER_KILL","killerId":1,"killerTeamId":100,"monsterType":"DRAGON","monsterSubType":"FIRE_DRAGON","position":{"x":9800,"y":4400}}
  ]'::jsonb,
  '[
    {"participantId":1,"championId":64,"championName":"Lee Sin","teamId":100,"teamPosition":"JUNGLE","frames":[
      {"timestamp":0,"currentGold":500,"totalGold":500,"level":1,"xp":0,"minionsKilled":0,"jungleMinionsKilled":0},
      {"timestamp":600000,"currentGold":1450,"totalGold":1950,"level":6,"xp":2400,"minionsKilled":4,"jungleMinionsKilled":38}
    ]}
  ]'::jsonb
);

-- Decision 1: a Bad gank with a GankError, at 10:00 — matches the eval golden dataset's shape
-- (tests/Clarity.AiCoach.Evals/GoldenDataset.cs) for consistency across the codebase's fixtures.
INSERT INTO analysis."decision_points" ("id", "participant_id", "timestamp_ms", "type", "observable_score", "true_state_score", "confidence", "engine_version", "quality", "quality_confidence")
VALUES ('55555555-5555-5555-5555-555555555551', '77777777-7777-7777-7777-777777777777', 600000, 'Gank', 0.400, 0.300, 0.75, 'e2e-fixture-1.0.0', 'Bad', 0.75);

INSERT INTO analysis."decisions" ("id", "decision_point_id", "action_description", "action_timestamp_ms")
VALUES ('88888888-8888-8888-8888-888888888881', '55555555-5555-5555-5555-555555555551', 'Ganked bot lane before checking wave state', 600000);

INSERT INTO analysis."errors" ("id", "decision_point_id", "taxonomy_code", "severity", "probable_cause", "confidence", "engine_version", "evidence_json")
VALUES ('99999999-9999-9999-9999-999999999991', '55555555-5555-5555-5555-555555555551', 'GankError', 'Medium', 'No wave state check before committing to the gank.', 0.75, 'e2e-fixture-1.0.0', '[]'::jsonb);

-- Decision 2: a Good objective contest with a strength, at 18:00.
INSERT INTO analysis."decision_points" ("id", "participant_id", "timestamp_ms", "type", "observable_score", "true_state_score", "confidence", "engine_version", "quality", "quality_confidence")
VALUES ('55555555-5555-5555-5555-555555555552', '77777777-7777-7777-7777-777777777777', 1080000, 'ObjectiveContest', 0.850, 0.800, 0.80, 'e2e-fixture-1.0.0', 'Good', 0.80);

INSERT INTO analysis."strengths" ("id", "decision_point_id", "category", "confidence", "engine_version", "evidence_json")
VALUES ('99999999-9999-9999-9999-999999999992', '55555555-5555-5555-5555-555555555552', 'ObjectiveSecuring', 0.80, 'e2e-fixture-1.0.0', '[]'::jsonb);

INSERT INTO analysis."insights" ("id", "match_id", "participant_id", "decision_point_id", "summary", "classification", "confidence", "engine_version", "created_at_utc")
VALUES ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', '44444444-4444-4444-4444-444444444444', '77777777-7777-7777-7777-777777777777', '55555555-5555-5555-5555-555555555551', 'Died to a gank at 14:32 after overextending post-recall.', 'Deterministic', 0.80, 'e2e-fixture-1.0.0', now());

-- Player profile + one recurring pattern — deliberately under the Pattern Engine's minimum
-- sample (only 1 match), so the dashboard's real "insufficient data" state renders for real.
INSERT INTO profile."player_profiles" ("id", "player_id", "win_rate", "average_kda", "average_cs_per_minute", "average_gold_per_minute", "average_xp_per_minute", "aggression_score", "risk_tolerance", "last_updated_at_utc")
VALUES ('22222222-2222-2222-2222-222222222222', '11111111-1111-1111-1111-111111111111', 0.4500, 2.80, 5.20, 380.50, 420.75, 0.6500, 0.7000, now());

INSERT INTO profile."patterns" ("id", "player_profile_id", "taxonomy_code", "occurrences", "games_affected", "games_sampled", "trend", "impact")
VALUES ('33333333-3333-3333-3333-333333333333', '22222222-2222-2222-2222-222222222222', 'GankError', 1, 1, 1, 'Increasing', 0.750);

INSERT INTO profile."root_causes" ("id", "pattern_id", "cause_description", "classification", "confidence", "engine_version")
VALUES ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', '33333333-3333-3333-3333-333333333333', 'Prioritizes immediate action over checking map state.', 'Deterministic', 0.75, 'e2e-fixture-1.0.0');

INSERT INTO profile."prevention_rules" ("id", "pattern_id", "description", "is_active")
VALUES ('cccccccc-cccc-cccc-cccc-cccccccccccc', '33333333-3333-3333-3333-333333333333',
  E'Before ganking: 1. Check wave state 2. Check allied CC availability 3. Check enemy jungler information.\nGoal: reduce low-value ganks below 0.5/game.', false);

UPDATE profile."patterns" SET "root_cause_id" = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', "prevention_rule_id" = 'cccccccc-cccc-cccc-cccc-cccccccccccc'
WHERE "id" = '33333333-3333-3333-3333-333333333333';

-- One seeded ChampionRecommendation directly (real generation is a documented, out-of-scope
-- backend gap — see plan's research notes) so the BEST FIT bucket has at least one real card.
INSERT INTO champion."champion_profiles" ("id", "champion_id", "champion_name", "patch_version", "mechanical_difficulty", "macro_complexity", "skillshot_dependency", "team_dependency", "scaling_curve", "snowball_potential", "combo_complexity", "meta_strength", "last_reviewed_at_utc")
VALUES ('dddddddd-dddd-dddd-dddd-dddddddddddd', 64, 'Lee Sin', '14.16', 0.8000, 0.7000, 0.6000, 0.4000, 0.5000, 0.7000, 0.7500, 0.6000, now());

INSERT INTO champion."champion_recommendations" ("id", "player_profile_id", "champion_profile_id", "bucket", "fit_score", "meta_strength_score", "reason", "engine_version", "generated_at_utc")
VALUES ('eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee', '22222222-2222-2222-2222-222222222222', 'dddddddd-dddd-dddd-dddd-dddddddddddd', 'BestFit', 0.8200, 0.6000, 'Aggressive early-game skirmishing matches your tracked style profile.', 'e2e-fixture-1.0.0', now());
```

- [ ] **Step 2: Write the seed runner**

```bash
cd frontend && npm install -D pg @types/pg
```

```typescript
// frontend/e2e/fixtures/seed.ts
import { readFileSync } from "node:fs";
import path from "node:path";
import { Client } from "pg";

export async function seed(connectionString: string): Promise<void> {
  const client = new Client({ connectionString });
  await client.connect();
  try {
    const sql = readFileSync(path.join(__dirname, "seed.sql"), "utf8");
    await client.query(sql);
  } finally {
    await client.end();
  }
}
```

- [ ] **Step 3: Commit**

```bash
git add frontend/e2e/ frontend/package.json frontend/package-lock.json
git commit -m "test(frontend): direct-SQL E2E fixture seed for one realistic match"
```

---

### Task 10: Playwright E2E happy path

**Files:**
- Create: `frontend/playwright.config.ts`
- Create: `frontend/e2e/global-setup.ts`
- Create: `frontend/e2e/happy-path.spec.ts`

- [ ] **Step 1: Install Playwright**

```bash
cd frontend && npm init playwright@latest -- --quiet --browser=chromium --no-examples
```

- [ ] **Step 2: `playwright.config.ts`**

```typescript
// frontend/playwright.config.ts
import { defineConfig } from "@playwright/test";

export default defineConfig({
  testDir: "./e2e",
  globalSetup: "./e2e/global-setup.ts",
  use: { baseURL: "http://localhost:3000" },
  webServer: {
    command: "npm run dev",
    url: "http://localhost:3000",
    reuseExistingServer: true,
    timeout: 60_000,
  },
});
```

- [ ] **Step 3: `global-setup.ts`**

```typescript
// frontend/e2e/global-setup.ts
import { seed } from "./fixtures/seed";

export default async function globalSetup() {
  const connectionString =
    process.env.CLARITY_E2E_DATABASE_URL ?? "postgres://clarity:changeme@localhost:5432/clarity";
  await seed(connectionString);
}
```

- [ ] **Step 4: Write the E2E happy-path spec**

```typescript
// frontend/e2e/happy-path.spec.ts
import { test, expect } from "@playwright/test";

const SEEDED_MATCH_ID = "44444444-4444-4444-4444-444444444444";

test("dashboard → match report → timeline click → champion recommendations", async ({ page }) => {
  await page.goto("/dashboard");
  await expect(page.getByRole("heading", { name: "Dashboard" })).toBeVisible();
  // Only one match is seeded — the Pattern Engine's minimum sample is 10, so this is the real
  // insufficient-data state, not a mock. Confirms the phase's required edge case actually works.
  await expect(page.getByText(/Not enough matches analyzed yet/)).toBeVisible();

  await page.goto(`/matches/${SEEDED_MATCH_ID}`);
  await expect(page.getByRole("heading", { name: /Defeat/ })).toBeVisible();
  await expect(page.getByText("Bad").first()).toBeVisible();

  const gankMarker = page.getByRole("button", { name: /10:00 — Gank/ });
  await expect(gankMarker).toBeVisible();
  await gankMarker.click();
  await expect(page.locator("#decision-55555555-5555-5555-5555-555555555551")).toHaveClass(/border-accent-blue/);

  await page.goto("/champions");
  await expect(page.getByText("BEST FIT")).toBeVisible();
  await expect(page.getByText("POTENTIAL")).toBeVisible();
  await expect(page.getByText("CHALLENGE")).toBeVisible();
  await expect(page.getByText("AVOID")).toBeVisible();
  await expect(page.getByText("Lee Sin")).toBeVisible();
});
```

- [ ] **Step 5: Run the E2E test against the full stack**

```bash
docker compose -f infrastructure/docker-compose.yml up -d postgres redis api
cd frontend
CLARITY_API_ORIGIN=http://localhost:8080 npx playwright test
```

Expected: PASS. If the API container needs migrations applied first, run `dotnet ef database update --project src/Clarity.Persistence --startup-project src/Clarity.Api` before seeding (the API does not auto-migrate on boot — confirm this against `Program.cs`; if it does auto-migrate, this step is a no-op).

- [ ] **Step 6: Commit**

```bash
git add frontend/
git commit -m "test(frontend): Playwright E2E happy path against the real docker-compose stack"
```

---

### Task 11: CI wiring and final validation

**Files:**
- Modify: `.github/workflows/ci.yml`

**Interfaces:** None — this task only adds a CI job and runs the full local validation pass; no new frontend code.

- [ ] **Step 1: Add a frontend job to the existing workflow**

```yaml
# .github/workflows/ci.yml — add this job alongside the existing build-and-test job
  frontend:
    runs-on: ubuntu-latest

    steps:
      - name: Checkout
        uses: actions/checkout@v4

      - name: Setup Node 24
        uses: actions/setup-node@v4
        with:
          node-version: "24.x"
          cache: "npm"
          cache-dependency-path: frontend/package-lock.json

      - name: Install dependencies
        working-directory: frontend
        run: npm ci

      - name: Lint
        working-directory: frontend
        run: npm run lint

      - name: Unit/component tests
        working-directory: frontend
        run: npm run test

      - name: Build
        working-directory: frontend
        run: npm run build
```

E2E is intentionally **not** added to CI in this step — it needs the full docker-compose stack (Postgres + API) plus a migrated, seeded database, which is a heavier CI setup than this phase's scope covers; it runs locally per Task 10 Step 5. Flagged here rather than silently skipped.

- [ ] **Step 2: Run the full local validation pass**

```bash
cd frontend && npm run lint && npm run test && npm run build
```

Expected: all three PASS with zero errors.

- [ ] **Step 3: Re-run the Playwright E2E test one more time end-to-end** (Task 10 Step 5's exact commands) to confirm nothing regressed after the CI file change.

- [ ] **Step 4: Commit**

```bash
git add .github/workflows/ci.yml
git commit -m "ci: add frontend build/lint/test job alongside the existing .NET job"
```

---

## Self-Review

- **Spec coverage:** §3 brand (Task 1) — covered. Dashboard fields incl. insufficient-data (Task 3) — covered, with the one confirmed gap (decision quality) disclosed rather than guessed. Match report: result/decision-quality/strengths/errors/key-moments/root-causes (Task 6) — covered (root causes surface via `errors[].probableCause`, the real field that carries this; there is no separate root-cause field on `DecisionErrorResponse` beyond that, confirmed from `Clarity.Contracts/Matches/DecisionPointResponse.cs`). Interactive timeline, embedded, click-to-jump (Task 7) — covered. Replay button hidden until real signal (Task 8) — covered. Champion Advisor four buckets from structured fields, no AI Coach call (Task 4) — covered. Training goal + accept action (Task 5) — covered. SWR only (Tasks 3–7) — covered. Empty/loading/error states on every page (Tasks 3–7, each page has an `error`/loading branch) — covered. Component tests for dashboard/timeline/champion cards, populated + empty (Tasks 3, 4, 7) — covered; Task 5/6 add the same pattern for training/decision-breakdown even though not explicitly named, consistent with "every page" edge-case handling. Playwright E2E happy path (Task 10) — covered. CI coordination, no second workflow file (Task 11) — covered. No backend changes (verified: every task's Files list is under `frontend/` except Task 11's single `.github/workflows/ci.yml` edit, matching the phase's explicit exception).
- **Placeholder scan:** no TBD/TODO/"add error handling" left in any step; every step has real, complete code.
- **Type consistency:** `DecisionQualityLevel`, `ChampionFitBucket`, `PatternTrend`, `MetricClassification`, `ErrorSeverity` string unions in `lib/api-client.ts` (Task 2) are reused verbatim (not redefined) by every component in Tasks 3–8 and by the seed SQL's literal values in Task 9 — checked field-by-field against the real C# enums.
