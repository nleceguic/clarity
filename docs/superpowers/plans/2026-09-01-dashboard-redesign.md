# Dashboard Visual Redesign Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Redesign the Dashboard (`frontend/app/dashboard/page.tsx`) so recent matches show a real champion portrait and a color-coded win/loss badge instead of plain text, the permanently-empty "Calidad de decisión"/"Decision quality" stat card is removed, the taxonomy-driven stat cards and the "Patrón recurrente" card get the same icon system the Training redesign already built, matching that page's visual language.

**Architecture:** A new static, generated mapping (`frontend/lib/champions/dataDragonIds.ts`) turns a numeric `championId` into a Riot Data Dragon champion-portrait URL; a new `ChampionPortrait` component wraps that with a lettered-avatar fallback for unmapped ids or failed image loads; a new `MatchCard` component (replacing the inline `<Link>` row in the Dashboard) combines the portrait with a severity-colored result badge. `StatCard` gains an optional `icon` prop so the Dashboard can pass it the same `TaxonomyIcon` component the Training redesign already built (`frontend/components/training/TaxonomyIcon.tsx`) — reused as-is, not duplicated.

**Tech Stack:** Next.js 16 (App Router, TypeScript), React 19, Tailwind CSS v4 (existing `@theme` tokens: `navy`, `primary-blue`, `accent-blue`, `surface`, `surface-muted`, `severity-high`, `severity-low`), Vitest + React Testing Library.

## Global Constraints

- Frontend-only — no changes to any `src/Clarity.*` backend project, contracts, or the database.
- No new npm dependencies. A plain `<img>` tag (not `next/image`) is used for the champion portrait — it
  points at an external CDN host (`ddragon.leagueoflegends.com`) not configured in `next.config.ts`'s image
  domains, and adding that configuration is out of scope for this pass. This triggers a known, accepted
  `@next/next/no-img-element` ESLint **warning** (confirmed severity `1` = warn, not error, via `npx eslint
  --print-config` — it does not fail the lint command's exit code). Do not attempt to "fix" this warning by
  switching to `next/image` or editing `next.config.ts` — it's an explicit, disclosed trade-off, not a gap.
- Every user-facing string goes through the existing `useLocale()`/`t()` i18n system
  (`frontend/lib/i18n/translations.ts`) — no hardcoded English or Spanish literals in JSX.
- Match existing Tailwind idiom in this codebase: `text-primary-blue/NN`, `border-primary-blue/10`, the
  `rounded-lg border ... bg-surface p-4` card shell, and the severity color tokens `severity-high`
  (`#B3261E`) / `severity-low` (`#1E7A4C`) already defined in `frontend/app/globals.css` — do not invent new
  colors.
- Reuse `TaxonomyIcon` from `frontend/components/training/TaxonomyIcon.tsx` as-is (already built, already
  covers all 13 `ErrorTaxonomyCode` members) — do not create a second icon component or duplicate its
  SVGs.
- The champion portrait mapping table is real data, generated from Riot's actual Data Dragon
  `champion.json` for patch `16.17.1` (downloaded during this plan's design session via
  `curl -s https://ddragon.leagueoflegends.com/cdn/16.17.1/data/en_US/champion.json`) — not hand-typed or
  guessed. Task 1 below contains the complete, exact 173-entry table to transcribe verbatim.

---

### Task 1: Champion Data Dragon mapping

**Files:**
- Create: `frontend/lib/champions/dataDragonIds.ts`
- Test: `frontend/lib/champions/dataDragonIds.test.ts`

**Interfaces:**
- Produces: `export const CHAMPION_ID_TO_DATA_DRAGON_KEY: Record<number, string>`, `export const
  DATA_DRAGON_PATCH_VERSION = "16.17.1"`, and `export function championPortraitUrl(championId: number):
  string | null` — all from `frontend/lib/champions/dataDragonIds.ts`. `ChampionPortrait` (Task 2) consumes
  `championPortraitUrl`.

- [ ] **Step 1: Write the failing tests**

```ts
// frontend/lib/champions/dataDragonIds.test.ts
import { describe, expect, it } from "vitest";
import { championPortraitUrl, DATA_DRAGON_PATCH_VERSION } from "./dataDragonIds";

describe("championPortraitUrl", () => {
  it("returns the Data Dragon CDN URL for a known championId", () => {
    expect(championPortraitUrl(64)).toBe(
      `https://ddragon.leagueoflegends.com/cdn/${DATA_DRAGON_PATCH_VERSION}/img/champion/LeeSin.png`,
    );
  });

  it("returns null for an unmapped championId", () => {
    expect(championPortraitUrl(999999)).toBeNull();
  });

  it("maps champions whose display name doesn't match their Data Dragon id by simple formula", () => {
    // Cho'Gath -> Chogath (not "Cho'Gath" or "ChoGath")
    expect(championPortraitUrl(31)).toBe(
      `https://ddragon.leagueoflegends.com/cdn/${DATA_DRAGON_PATCH_VERSION}/img/champion/Chogath.png`,
    );
    // Wukong -> MonkeyKing (completely different id, not derivable from the display name at all)
    expect(championPortraitUrl(62)).toBe(
      `https://ddragon.leagueoflegends.com/cdn/${DATA_DRAGON_PATCH_VERSION}/img/champion/MonkeyKing.png`,
    );
  });
});
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `cd frontend && npx vitest run lib/champions/dataDragonIds.test.ts`
Expected: FAIL — `Cannot find module './dataDragonIds'`.

- [ ] **Step 3: Write the implementation**

```ts
// frontend/lib/champions/dataDragonIds.ts
/** Maps a match's numeric `championId` (Riot's `key` field) to its Riot Data Dragon champion image id
 * (Riot's `id` field) — the two are NOT always derivable from the champion's display name by formula
 * (Wukong -> MonkeyKing, Kai'Sa -> Kaisa, Cho'Gath -> Chogath, Dr. Mundo -> DrMundo, etc.), so this is
 * real data generated from Riot's own champion.json for patch 16.17.1
 * (`curl -s https://ddragon.leagueoflegends.com/cdn/16.17.1/data/en_US/champion.json`), not guessed. */
export const CHAMPION_ID_TO_DATA_DRAGON_KEY: Record<number, string> = {
  1: "Annie",
  2: "Olaf",
  3: "Galio",
  4: "TwistedFate",
  5: "XinZhao",
  6: "Urgot",
  7: "Leblanc",
  8: "Vladimir",
  9: "Fiddlesticks",
  10: "Kayle",
  11: "MasterYi",
  12: "Alistar",
  13: "Ryze",
  14: "Sion",
  15: "Sivir",
  16: "Soraka",
  17: "Teemo",
  18: "Tristana",
  19: "Warwick",
  20: "Nunu",
  21: "MissFortune",
  22: "Ashe",
  23: "Tryndamere",
  24: "Jax",
  25: "Morgana",
  26: "Zilean",
  27: "Singed",
  28: "Evelynn",
  29: "Twitch",
  30: "Karthus",
  31: "Chogath",
  32: "Amumu",
  33: "Rammus",
  34: "Anivia",
  35: "Shaco",
  36: "DrMundo",
  37: "Sona",
  38: "Kassadin",
  39: "Irelia",
  40: "Janna",
  41: "Gangplank",
  42: "Corki",
  43: "Karma",
  44: "Taric",
  45: "Veigar",
  48: "Trundle",
  50: "Swain",
  51: "Caitlyn",
  53: "Blitzcrank",
  54: "Malphite",
  55: "Katarina",
  56: "Nocturne",
  57: "Maokai",
  58: "Renekton",
  59: "JarvanIV",
  60: "Elise",
  61: "Orianna",
  62: "MonkeyKing",
  63: "Brand",
  64: "LeeSin",
  67: "Vayne",
  68: "Rumble",
  69: "Cassiopeia",
  72: "Skarner",
  74: "Heimerdinger",
  75: "Nasus",
  76: "Nidalee",
  77: "Udyr",
  78: "Poppy",
  79: "Gragas",
  80: "Pantheon",
  81: "Ezreal",
  82: "Mordekaiser",
  83: "Yorick",
  84: "Akali",
  85: "Kennen",
  86: "Garen",
  89: "Leona",
  90: "Malzahar",
  91: "Talon",
  92: "Riven",
  96: "KogMaw",
  98: "Shen",
  99: "Lux",
  101: "Xerath",
  102: "Shyvana",
  103: "Ahri",
  104: "Graves",
  105: "Fizz",
  106: "Volibear",
  107: "Rengar",
  110: "Varus",
  111: "Nautilus",
  112: "Viktor",
  113: "Sejuani",
  114: "Fiora",
  115: "Ziggs",
  117: "Lulu",
  119: "Draven",
  120: "Hecarim",
  121: "Khazix",
  122: "Darius",
  126: "Jayce",
  127: "Lissandra",
  131: "Diana",
  133: "Quinn",
  134: "Syndra",
  136: "AurelionSol",
  141: "Kayn",
  142: "Zoe",
  143: "Zyra",
  145: "Kaisa",
  147: "Seraphine",
  150: "Gnar",
  154: "Zac",
  157: "Yasuo",
  161: "Velkoz",
  163: "Taliyah",
  164: "Camille",
  166: "Akshan",
  200: "Belveth",
  201: "Braum",
  202: "Jhin",
  203: "Kindred",
  221: "Zeri",
  222: "Jinx",
  223: "TahmKench",
  233: "Briar",
  234: "Viego",
  235: "Senna",
  236: "Lucian",
  238: "Zed",
  240: "Kled",
  245: "Ekko",
  246: "Qiyana",
  254: "Vi",
  266: "Aatrox",
  267: "Nami",
  268: "Azir",
  350: "Yuumi",
  360: "Samira",
  412: "Thresh",
  420: "Illaoi",
  421: "RekSai",
  427: "Ivern",
  429: "Kalista",
  432: "Bard",
  497: "Rakan",
  498: "Xayah",
  516: "Ornn",
  517: "Sylas",
  518: "Neeko",
  523: "Aphelios",
  526: "Rell",
  555: "Pyke",
  711: "Vex",
  777: "Yone",
  799: "Ambessa",
  800: "Mel",
  804: "Yunara",
  805: "Locke",
  875: "Sett",
  876: "Lillia",
  887: "Gwen",
  888: "Renata",
  893: "Aurora",
  895: "Nilah",
  897: "KSante",
  901: "Smolder",
  902: "Milio",
  904: "Zaahen",
  910: "Hwei",
  950: "Naafiri",
};

export const DATA_DRAGON_PATCH_VERSION = "16.17.1";

/** Returns the Data Dragon champion-portrait URL for a `championId`, or `null` when it isn't in
 * `CHAMPION_ID_TO_DATA_DRAGON_KEY` (a champion released after this table was generated) — callers render
 * an explicit fallback for `null` rather than requesting a URL that would 404. */
export function championPortraitUrl(championId: number): string | null {
  const key = CHAMPION_ID_TO_DATA_DRAGON_KEY[championId];
  return key ? `https://ddragon.leagueoflegends.com/cdn/${DATA_DRAGON_PATCH_VERSION}/img/champion/${key}.png` : null;
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `cd frontend && npx vitest run lib/champions/dataDragonIds.test.ts`
Expected: PASS — all 3 tests green.

- [ ] **Step 5: Commit**

```bash
git add frontend/lib/champions/dataDragonIds.ts frontend/lib/champions/dataDragonIds.test.ts
git commit -m "feat(frontend): add championId to Data Dragon portrait URL mapping"
```

---

### Task 2: `ChampionPortrait` component

**Files:**
- Create: `frontend/components/dashboard/ChampionPortrait.tsx`
- Test: `frontend/components/dashboard/ChampionPortrait.test.tsx`

**Interfaces:**
- Consumes: `championPortraitUrl(championId: number): string | null` (Task 1) from
  `@/lib/champions/dataDragonIds`.
- Produces: `function ChampionPortrait({ championId, championName, size = 40 }: { championId: number;
  championName: string; size?: number }): ReactElement`, consumed by `MatchCard` (Task 3).

- [ ] **Step 1: Write the failing tests**

```tsx
// frontend/components/dashboard/ChampionPortrait.test.tsx
import { render, screen, fireEvent } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ChampionPortrait } from "./ChampionPortrait";

describe("ChampionPortrait", () => {
  it("renders an img with the Data Dragon URL for a known championId", () => {
    render(<ChampionPortrait championId={64} championName="Lee Sin" />);
    const img = screen.getByRole("img", { name: "Lee Sin" });
    expect(img).toHaveAttribute("src", expect.stringContaining("LeeSin.png"));
  });

  it("renders a lettered fallback for an unmapped championId", () => {
    render(<ChampionPortrait championId={999999} championName="Some New Champ" />);
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
    expect(screen.getByText("SO")).toBeInTheDocument();
  });

  it("falls back to the lettered avatar when the real image fails to load", () => {
    render(<ChampionPortrait championId={64} championName="Lee Sin" />);
    const img = screen.getByRole("img", { name: "Lee Sin" });
    fireEvent.error(img);
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
    expect(screen.getByText("LE")).toBeInTheDocument();
  });
});
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `cd frontend && npx vitest run components/dashboard/ChampionPortrait.test.tsx`
Expected: FAIL — `Cannot find module './ChampionPortrait'`.

- [ ] **Step 3: Write the implementation**

```tsx
// frontend/components/dashboard/ChampionPortrait.tsx
"use client";

import { useState } from "react";
import { championPortraitUrl } from "@/lib/champions/dataDragonIds";

interface ChampionPortraitProps {
  championId: number;
  championName: string;
  size?: number;
}

/** Real Data Dragon champion portrait when available; falls back to a lettered avatar circle for an
 * unmapped championId or a failed image load (network/CDN issue) — same visual shape either way, so
 * callers never need to branch on which case they're in. */
export function ChampionPortrait({ championId, championName, size = 40 }: ChampionPortraitProps) {
  const [failed, setFailed] = useState(false);
  const url = championPortraitUrl(championId);
  const style = { width: size, height: size };

  if (!url || failed) {
    const initials = championName.slice(0, 2).toUpperCase();
    return (
      <div
        style={style}
        className="flex shrink-0 items-center justify-center rounded-full bg-accent-blue/10 text-xs font-semibold text-primary-blue"
      >
        {initials}
      </div>
    );
  }

  // eslint-disable-next-line @next/next/no-img-element -- external CDN host (ddragon.leagueoflegends.com)
  // not configured in next.config.ts; see this plan's Global Constraints for why next/image is out of
  // scope here.
  return (
    <img
      src={url}
      alt={championName}
      width={size}
      height={size}
      style={style}
      className="shrink-0 rounded-full object-cover"
      onError={() => setFailed(true)}
    />
  );
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `cd frontend && npx vitest run components/dashboard/ChampionPortrait.test.tsx`
Expected: PASS — all 3 tests green.

- [ ] **Step 5: Commit**

```bash
git add frontend/components/dashboard/ChampionPortrait.tsx frontend/components/dashboard/ChampionPortrait.test.tsx
git commit -m "feat(frontend): add ChampionPortrait with lettered-avatar fallback"
```

---

### Task 3: `MatchCard` component

**Files:**
- Create: `frontend/components/dashboard/MatchCard.tsx`
- Test: `frontend/components/dashboard/MatchCard.test.tsx`

**Interfaces:**
- Consumes: `ChampionPortrait` (Task 2) from `@/components/dashboard/ChampionPortrait`; `formatDate(iso:
  string, locale: Locale): string` from `@/lib/format` (existing, unchanged); `"dashboard.victory"` /
  `"dashboard.defeat"` translation keys (existing, unchanged) via `t()`; `MatchSummaryResponse` type from
  `@/lib/api-client` (existing, unchanged).
- Produces: `function MatchCard({ match }: { match: MatchSummaryResponse }): ReactElement`, consumed by
  `frontend/app/dashboard/page.tsx` in Task 4.

- [ ] **Step 1: Write the failing tests**

```tsx
// frontend/components/dashboard/MatchCard.test.tsx
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { MatchCard } from "./MatchCard";
import type { MatchSummaryResponse } from "@/lib/api-client";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

const winMatch: MatchSummaryResponse = {
  matchId: "m1",
  riotMatchId: "EUW1_1",
  gameStartUtc: "2026-08-25T00:00:00Z",
  durationSeconds: 1800,
  queueId: 420,
  championId: 64,
  championName: "Lee Sin",
  role: "Jungle",
  win: true,
};

describe("MatchCard", () => {
  it("renders a green victory badge, the champion name, and links to the match detail page", () => {
    render(
      <LocaleProvider>
        <MatchCard match={winMatch} />
      </LocaleProvider>,
    );
    expect(screen.getByText("Lee Sin")).toBeInTheDocument();
    expect(screen.getByText("Victory")).toHaveClass("text-severity-low");
    expect(screen.getByRole("link")).toHaveAttribute("href", "/matches/m1");
  });

  it("renders a red defeat badge for a loss", () => {
    render(
      <LocaleProvider>
        <MatchCard match={{ ...winMatch, win: false }} />
      </LocaleProvider>,
    );
    expect(screen.getByText("Defeat")).toHaveClass("text-severity-high");
  });
});
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `cd frontend && npx vitest run components/dashboard/MatchCard.test.tsx`
Expected: FAIL — `Cannot find module './MatchCard'`.

- [ ] **Step 3: Write the implementation**

```tsx
// frontend/components/dashboard/MatchCard.tsx
"use client";

import Link from "next/link";
import type { MatchSummaryResponse } from "@/lib/api-client";
import { ChampionPortrait } from "@/components/dashboard/ChampionPortrait";
import { formatDate } from "@/lib/format";
import { useLocale } from "@/lib/i18n/LocaleContext";

interface MatchCardProps {
  match: MatchSummaryResponse;
}

export function MatchCard({ match }: MatchCardProps) {
  const { locale, t } = useLocale();

  return (
    <Link
      href={`/matches/${match.matchId}`}
      className="flex items-center gap-3 rounded-lg border border-primary-blue/10 bg-surface p-4 hover:bg-surface-muted"
    >
      <ChampionPortrait championId={match.championId} championName={match.championName} />
      <div className="flex-1">
        <div className="font-medium text-navy">{match.championName}</div>
        <div className="text-sm text-primary-blue/70">{formatDate(match.gameStartUtc, locale)}</div>
      </div>
      <span
        className={
          match.win
            ? "rounded-full bg-severity-low/10 px-2 py-0.5 text-xs font-semibold text-severity-low"
            : "rounded-full bg-severity-high/10 px-2 py-0.5 text-xs font-semibold text-severity-high"
        }
      >
        {match.win ? t("dashboard.victory") : t("dashboard.defeat")}
      </span>
    </Link>
  );
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `cd frontend && npx vitest run components/dashboard/MatchCard.test.tsx`
Expected: PASS — both tests green.

- [ ] **Step 5: Commit**

```bash
git add frontend/components/dashboard/MatchCard.tsx frontend/components/dashboard/MatchCard.test.tsx
git commit -m "feat(frontend): add MatchCard with champion portrait and win/loss badge"
```

---

### Task 4: Wire `MatchCard` into the Dashboard

**Files:**
- Modify: `frontend/app/dashboard/page.tsx`

**Interfaces:**
- Consumes: `MatchCard` (Task 3) from `@/components/dashboard/MatchCard`.

- [ ] **Step 1: Replace the `Link` import with `MatchCard`, and drop the now-unused `formatDate` import**

In `frontend/app/dashboard/page.tsx`, replace:

```tsx
import Link from "next/link";
import useSWR, { mutate } from "swr";
import { api } from "@/lib/api-client";
import { StatCard } from "@/components/dashboard/StatCard";
import { InsufficientDataNotice } from "@/components/dashboard/InsufficientDataNotice";
import { AccountLinkForm } from "@/components/dashboard/AccountLinkForm";
import { LinkedAccountBar } from "@/components/dashboard/LinkedAccountBar";
import { formatDate, formatPercent } from "@/lib/format";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { TAXONOMY_LABELS, TREND_LABELS, localize } from "@/lib/i18n/translations";
```

with:

```tsx
import useSWR, { mutate } from "swr";
import { api } from "@/lib/api-client";
import { StatCard } from "@/components/dashboard/StatCard";
import { InsufficientDataNotice } from "@/components/dashboard/InsufficientDataNotice";
import { AccountLinkForm } from "@/components/dashboard/AccountLinkForm";
import { LinkedAccountBar } from "@/components/dashboard/LinkedAccountBar";
import { MatchCard } from "@/components/dashboard/MatchCard";
import { formatPercent } from "@/lib/format";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { TAXONOMY_LABELS, TREND_LABELS, localize } from "@/lib/i18n/translations";
```

(`formatDate` moved into `MatchCard` itself in Task 3; `Link` is no longer used directly on this page once
Step 2 below lands — `MatchCard` owns its own `Link`.)

- [ ] **Step 2: Replace the inline match-list block with `MatchCard`**

Replace this block:

```tsx
          <div className="space-y-2">
            {matches.data.map((m) => (
              <Link
                key={m.matchId}
                href={`/matches/${m.matchId}`}
                className="flex items-center justify-between rounded-lg border border-primary-blue/10 bg-surface p-4 hover:bg-surface-muted"
              >
                <span className="font-medium text-navy">
                  {m.win ? t("dashboard.victory") : t("dashboard.defeat")} — {m.championName}
                </span>
                <span className="text-sm text-primary-blue/70">{formatDate(m.gameStartUtc, locale)}</span>
              </Link>
            ))}
          </div>
```

with:

```tsx
          <div className="space-y-2">
            {matches.data.map((m) => (
              <MatchCard key={m.matchId} match={m} />
            ))}
          </div>
```

- [ ] **Step 3: Type-check**

Run: `cd frontend && npx tsc --noEmit`
Expected: no errors. (If `locale` or `t` show as unused in this file after this change, they are not — both
are still used elsewhere on the page for the stat cards and other labels.)

- [ ] **Step 4: Commit**

```bash
git add frontend/app/dashboard/page.tsx
git commit -m "refactor(frontend): use MatchCard for the Dashboard's recent-matches list"
```

---

### Task 5: `StatCard` optional icon prop

**Files:**
- Modify: `frontend/components/dashboard/StatCard.tsx`
- Modify: `frontend/components/dashboard/StatCard.test.tsx`

**Interfaces:**
- Produces: `StatCard` gains an optional `icon?: ReactElement` prop, rendered to the left of `label`.
  Consumed by `frontend/app/dashboard/page.tsx` in Task 6 (passing `TaxonomyIcon` instances).

- [ ] **Step 1: Add the failing test**

Add this test to the existing `describe("StatCard", ...)` block in
`frontend/components/dashboard/StatCard.test.tsx` (after the existing two `it` blocks, before the closing
`});`):

```tsx
  it("renders an optional icon next to the label", () => {
    render(
      <LocaleProvider>
        <StatCard label="Top weakness" value="Vision error" icon={<span data-testid="stat-icon">icon</span>} />
      </LocaleProvider>,
    );
    expect(screen.getByTestId("stat-icon")).toBeInTheDocument();
  });
```

- [ ] **Step 2: Run the tests to verify the new one fails**

Run: `cd frontend && npx vitest run components/dashboard/StatCard.test.tsx`
Expected: FAIL on the new test — `icon` is not a valid prop on `StatCardProps` (TypeScript error) or the
test element isn't found.

- [ ] **Step 3: Update the component**

Replace the full contents of `frontend/components/dashboard/StatCard.tsx` with:

```tsx
"use client";

import type { ReactElement } from "react";
import { useLocale } from "@/lib/i18n/LocaleContext";

interface StatCardProps {
  label: string;
  value: string | null;
  unavailableReason?: string;
  icon?: ReactElement;
}

export function StatCard({ label, value, unavailableReason, icon }: StatCardProps) {
  const { locale } = useLocale();
  return (
    <div className="rounded-lg border border-primary-blue/10 bg-surface p-4 shadow-sm">
      <div className="flex items-center gap-2 text-sm text-primary-blue/70">
        {icon}
        {label}
      </div>
      {value !== null ? (
        <div className="mt-1 text-2xl font-semibold text-navy tabular-nums">{value}</div>
      ) : (
        <div className="mt-1 text-sm text-primary-blue/50">
          {unavailableReason ?? (locale === "es" ? "No disponible" : "Not available")}
        </div>
      )}
    </div>
  );
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `cd frontend && npx vitest run components/dashboard/StatCard.test.tsx`
Expected: PASS — all 3 tests green.

- [ ] **Step 5: Commit**

```bash
git add frontend/components/dashboard/StatCard.tsx frontend/components/dashboard/StatCard.test.tsx
git commit -m "feat(frontend): add optional icon prop to StatCard"
```

---

### Task 6: Update the stat grid — icons, and remove the dead decision-quality card

**Files:**
- Modify: `frontend/app/dashboard/page.tsx`
- Modify: `frontend/lib/i18n/translations.ts`

**Interfaces:**
- Consumes: `TaxonomyIcon` (already built, from the Training redesign) from
  `@/components/training/TaxonomyIcon`; `StatCard`'s `icon` prop (Task 5).

- [ ] **Step 1: Add the `TaxonomyIcon` import**

In `frontend/app/dashboard/page.tsx`, add this import alongside the existing ones (after the `MatchCard`
import added in Task 4):

```tsx
import { TaxonomyIcon } from "@/components/training/TaxonomyIcon";
```

- [ ] **Step 2: Replace the stat grid**

Replace this block:

```tsx
      <div className="grid grid-cols-2 gap-4 sm:grid-cols-3">
        <StatCard
          label={t("dashboard.winrate")}
          value={profile.data.isAvailable && profile.data.winRate !== null ? formatPercent(profile.data.winRate) : null}
          unavailableReason={profile.data.unavailableReason ?? undefined}
        />
        {/* No backend aggregate exists for this yet — see plan's research notes. Disclosed to the
            product owner rather than fabricated client-side or silently dropped. */}
        <StatCard label={t("dashboard.decisionQuality")} value={null} unavailableReason={t("dashboard.decisionQualityUnavailable")} />
        <StatCard
          label={t("dashboard.topStrength")}
          value={topStrength?.category ?? null}
          unavailableReason={t("dashboard.topStrengthUnavailable")}
        />
        <StatCard
          label={t("dashboard.topWeakness")}
          value={topPattern ? localize(TAXONOMY_LABELS, locale, topPattern.taxonomyCode) : null}
          unavailableReason={t("dashboard.topWeaknessUnavailable")}
        />
        <StatCard
          label={t("dashboard.currentFocus")}
          value={currentFocus?.targetMetricDescription ?? null}
          unavailableReason={t("dashboard.currentFocusUnavailable")}
        />
        <StatCard
          label={t("dashboard.mostImproved")}
          value={
            currentFocus?.currentPatternSnapshot?.trend === "Decreasing" ? currentFocus.targetMetricDescription : null
          }
          unavailableReason={t("dashboard.mostImprovedUnavailable")}
        />
      </div>
```

with:

```tsx
      <div className="grid grid-cols-2 gap-4 sm:grid-cols-3">
        <StatCard
          label={t("dashboard.winrate")}
          value={profile.data.isAvailable && profile.data.winRate !== null ? formatPercent(profile.data.winRate) : null}
          unavailableReason={profile.data.unavailableReason ?? undefined}
        />
        <StatCard
          label={t("dashboard.topStrength")}
          value={topStrength?.category ?? null}
          unavailableReason={t("dashboard.topStrengthUnavailable")}
        />
        <StatCard
          label={t("dashboard.topWeakness")}
          value={topPattern ? localize(TAXONOMY_LABELS, locale, topPattern.taxonomyCode) : null}
          unavailableReason={t("dashboard.topWeaknessUnavailable")}
          icon={topPattern ? <TaxonomyIcon taxonomyCode={topPattern.taxonomyCode} /> : undefined}
        />
        <StatCard
          label={t("dashboard.currentFocus")}
          value={currentFocus?.targetMetricDescription ?? null}
          unavailableReason={t("dashboard.currentFocusUnavailable")}
          icon={
            currentFocus?.currentPatternSnapshot?.taxonomyCode ? (
              <TaxonomyIcon taxonomyCode={currentFocus.currentPatternSnapshot.taxonomyCode} />
            ) : undefined
          }
        />
        <StatCard
          label={t("dashboard.mostImproved")}
          value={
            currentFocus?.currentPatternSnapshot?.trend === "Decreasing" ? currentFocus.targetMetricDescription : null
          }
          unavailableReason={t("dashboard.mostImprovedUnavailable")}
          icon={
            currentFocus?.currentPatternSnapshot?.trend === "Decreasing" && currentFocus.currentPatternSnapshot.taxonomyCode ? (
              <TaxonomyIcon taxonomyCode={currentFocus.currentPatternSnapshot.taxonomyCode} />
            ) : undefined
          }
        />
      </div>
```

- [ ] **Step 3: Remove the now-unused `dashboard.decisionQuality`/`dashboard.decisionQualityUnavailable` keys**

In `frontend/lib/i18n/translations.ts`, remove these two lines from the `en` object:

```ts
  "dashboard.decisionQuality": "Decision quality",
  "dashboard.decisionQualityUnavailable": "not yet available from the API",
```

and these two lines from the `es` object:

```ts
  "dashboard.decisionQuality": "Calidad de decisión",
  "dashboard.decisionQualityUnavailable": "aún no disponible desde la API",
```

(Do not remove `match.decisionQualityBreakdown` — that's a different, unrelated key used on the match
detail page, `frontend/app/matches/[id]/page.tsx:52`.)

- [ ] **Step 4: Type-check**

Run: `cd frontend && npx tsc --noEmit`
Expected: no errors (removing the two keys from both `en` and `es` keeps `TranslationKey` — derived from
`en`'s keys — in sync with `es`'s `Record<TranslationKey, string>` constraint).

- [ ] **Step 5: Manual verification against the running dev server**

The frontend dev server is already running at `http://localhost:3000`. Navigate to
`http://localhost:3000/dashboard` and confirm: the stat grid shows 5 cards, not 6; "Debilidad principal"
("Top weakness") and — when present — "Foco actual"/"Mayor mejora" show a small icon next to their label.
(If the dev server isn't running, start it with `cd frontend && npm run dev`.)

- [ ] **Step 6: Commit**

```bash
git add frontend/app/dashboard/page.tsx frontend/lib/i18n/translations.ts
git commit -m "refactor(frontend): add taxonomy icons to stat cards, remove dead decision-quality card"
```

---

### Task 7: Restructure the "Patrón recurrente" card

**Files:**
- Modify: `frontend/app/dashboard/page.tsx`
- Modify: `frontend/lib/i18n/translations.ts`

**Interfaces:**
- Consumes: `TaxonomyIcon` (imported in Task 6); `"training.frequencyChip"` (already exists from the
  Training redesign, format `"{occurrences}/{gamesSampled} games"` / `"...partidas"`).

- [ ] **Step 1: Add the new translation keys**

In `frontend/lib/i18n/translations.ts`, add this key to the `en` object immediately after
`"dashboard.patternSummary"`:

```ts
  "dashboard.recurringPatternBody": "Affecting {gamesAffected} of {gamesSampled} games sampled, trend: {trend}.",
```

and this key to the `es` object immediately after `"dashboard.patternSummary"`:

```ts
  "dashboard.recurringPatternBody": "Afecta a {gamesAffected} de {gamesSampled} partidas muestreadas, tendencia: {trend}.",
```

Then remove the now-unused `"dashboard.patternSummary"` line from both objects (confirmed via `grep -rn
"patternSummary"` that it's only referenced in `dashboard/page.tsx`, which Step 2 below stops using it
from):

```ts
  "dashboard.patternSummary": "{code} — {occurrences} times across {gamesAffected} of {gamesSampled} games ({trend}).",
```

(English) and

```ts
  "dashboard.patternSummary": "{code} — {occurrences} veces en {gamesAffected} de {gamesSampled} partidas ({trend}).",
```

(Spanish).

- [ ] **Step 2: Replace the "Patrón recurrente" block**

Replace this block in `frontend/app/dashboard/page.tsx`:

```tsx
      {topPattern && (
        <div className="rounded-lg border border-primary-blue/10 bg-surface p-4">
          <h2 className="text-sm font-medium text-primary-blue">{t("dashboard.recurringPattern")}</h2>
          <p className="mt-1 text-navy">
            {t("dashboard.patternSummary", {
              code: localize(TAXONOMY_LABELS, locale, topPattern.taxonomyCode),
              occurrences: topPattern.occurrences,
              gamesAffected: topPattern.gamesAffected,
              gamesSampled: topPattern.gamesSampled,
              trend: localize(TREND_LABELS, locale, topPattern.trend),
            })}
          </p>
        </div>
      )}
```

with:

```tsx
      {topPattern && (
        <section className="space-y-2">
          <h2 className="text-sm font-medium text-primary-blue">{t("dashboard.recurringPattern")}</h2>
          <div className="space-y-2 rounded-lg border border-primary-blue/10 bg-surface p-4">
            <div className="flex items-center justify-between">
              <div className="flex items-center gap-2">
                <TaxonomyIcon taxonomyCode={topPattern.taxonomyCode} />
                <span className="font-medium text-navy">{localize(TAXONOMY_LABELS, locale, topPattern.taxonomyCode)}</span>
              </div>
              <span className="rounded-full bg-surface-muted px-2 py-0.5 text-xs text-primary-blue/70">
                {t("training.frequencyChip", { occurrences: topPattern.occurrences, gamesSampled: topPattern.gamesSampled })}
              </span>
            </div>
            <p className="text-sm text-navy">
              {t("dashboard.recurringPatternBody", {
                gamesAffected: topPattern.gamesAffected,
                gamesSampled: topPattern.gamesSampled,
                trend: localize(TREND_LABELS, locale, topPattern.trend),
              })}
            </p>
          </div>
        </section>
      )}
```

- [ ] **Step 3: Type-check**

Run: `cd frontend && npx tsc --noEmit`
Expected: no errors.

- [ ] **Step 4: Manual verification against the running dev server**

Navigate to `http://localhost:3000/dashboard`. If the test player has a recurring pattern, confirm the
"Patrón recurrente"/"Recurring pattern" section now shows an icon + taxonomy label + frequency chip header
above the trend sentence, matching the visual style of the Training page's rule cards.

- [ ] **Step 5: Commit**

```bash
git add frontend/app/dashboard/page.tsx frontend/lib/i18n/translations.ts
git commit -m "feat(frontend): restructure the recurring-pattern card with an icon and frequency chip"
```

---

### Task 8: Final verification

**Files:** None created or modified — this task only verifies.

**Interfaces:** None.

- [ ] **Step 1: Full frontend verification**

Run, from `frontend/`:

```bash
npx tsc --noEmit
npx vitest run
npx eslint app/dashboard/page.tsx components/dashboard/StatCard.tsx components/dashboard/StatCard.test.tsx components/dashboard/MatchCard.tsx components/dashboard/MatchCard.test.tsx components/dashboard/ChampionPortrait.tsx components/dashboard/ChampionPortrait.test.tsx lib/champions/dataDragonIds.ts lib/champions/dataDragonIds.test.ts lib/i18n/translations.ts
```

Expected: `tsc` reports no errors; `vitest run` shows every test file passing (the full suite, not just the
ones touched in this plan); `eslint` reports zero errors — a `@next/next/no-img-element` **warning** on
`ChampionPortrait.tsx` is expected and acceptable per this plan's Global Constraints (it does not fail the
command).

- [ ] **Step 2: Manual browser verification**

Navigate to `http://localhost:3000/dashboard` (dev server already running per Task 6 Step 5). Confirm:
- Recent-matches rows show a real champion portrait (or a lettered fallback), and a green "Victoria"/
  "Victory" or red "Derrota"/"Defeat" badge.
- The stat grid has 5 cards, not 6 — no "Calidad de decisión"/"Decision quality" card.
- "Debilidad principal"/"Top weakness" and (when present) "Foco actual"/"Mayor mejora" show a taxonomy
  icon next to the label.
- The recurring-pattern card (when a pattern exists) shows the icon + label + frequency-chip header.
- Toggling the EN/ES switch in the navbar re-renders every new/changed string in the selected language.

- [ ] **Step 3: Commit**

Nothing to commit for this task if all checks pass — it's verification-only. If any check fails, fix it as
part of resolving that specific finding (do not silently skip ahead).

## Self-Review Notes

- **Spec coverage:** §1 (Data Dragon mapping) → Task 1. §2 (`ChampionPortrait`) → Task 2. §3 (`MatchCard`)
  → Tasks 3–4. §4 (stat card icons) → Tasks 5–6. §5 (dead card removal) → Task 6. §6 (recurring-pattern
  card) → Task 7. Testing section → covered across Tasks 1–3 and 8. Non-goals (no `LinkedAccountBar`
  changes, no winrate color-coding, no backend changes, no new dependencies, no live `versions.json`
  fetch) — respected throughout; no task touches those.
- **Placeholder scan:** no TBD/TODO; every step has literal, complete code or an exact runnable command.
  The 173-entry mapping table in Task 1 is the complete, real table generated during this plan's design
  session, not a truncated sample.
- **Type consistency:** `championPortraitUrl(championId: number): string | null` (Task 1) matches its use
  in `ChampionPortrait` (Task 2). `ChampionPortrait({ championId, championName, size })` (Task 2) matches
  its use in `MatchCard` (Task 3: `championId={match.championId} championName={match.championName}`, no
  `size` override needed since the 40px default matches the design). `MatchCard({ match })` (Task 3)
  matches its use in `dashboard/page.tsx` (Task 4: `<MatchCard key={m.matchId} match={m} />`). `StatCard`'s
  new `icon?: ReactElement` prop (Task 5) matches its use in Task 6's three `<TaxonomyIcon ... />` call
  sites. `TaxonomyIcon({ taxonomyCode }: { taxonomyCode: string })` (pre-existing, from the Training
  redesign) is used identically in Tasks 6 and 7.
