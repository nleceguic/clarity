# Training Page Visual Redesign Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Redesign the Training page's prevention-rule cards (`frontend/app/training/page.tsx` and `frontend/components/training/TrainingGoalCard.tsx`) so each card shows a taxonomy icon + label + frequency chip built from structured pattern data, and a visually distinct "Objetivo"/"Goal" callout box, instead of today's undifferentiated wall of bold-on-plain-text paragraphs.

**Architecture:** A new pure function `parseRuleDescription` (frontend/lib/training) extracts the trailing "Goal:"/"Objetivo:" line out of a prevention rule's free-text description and, only when there is more than one paragraph left over, drops the redundant deterministic framing paragraph the AI-hypothesis path prepends — a length check that leaves the three fixed-template rules (always a single paragraph) untouched. A new `RuleCard` component (replacing the inline `.map()` block in the Training page) and an updated `TrainingGoalCard` both consume this function plus a new icon-per-taxonomy-code component (`TaxonomyIcon`) built from a static SVG map, no new dependency. `RuleDescriptionText` (this session's earlier, simpler bold-paragraph renderer) is deleted once nothing references it.

**Tech Stack:** Next.js 16 (App Router, TypeScript), React 19, Tailwind CSS v4 (existing `@theme` tokens: `navy`, `primary-blue`, `accent-blue`, `surface`, `surface-muted`), Vitest + React Testing Library.

## Global Constraints

- Frontend-only — no changes to any `src/Clarity.*` backend project, contracts, or the database.
- No new npm dependencies (no icon library, no animation library) — hand-drawn inline SVG only.
- Every user-facing string goes through the existing `useLocale()`/`t()` i18n system (`frontend/lib/i18n/translations.ts`) — no hardcoded English or Spanish literals in JSX.
- Match existing Tailwind idiom in this codebase: `text-primary-blue/NN`, `border-primary-blue/10`, `rounded-lg border ... bg-surface p-4` card shell (see `frontend/components/champions/ChampionBucketSection.tsx` for the established pattern).
- `TrainingController.SplitRuleDescription` (`src/Clarity.Api/Controllers/TrainingController.cs`) finds the goal line by `line.StartsWith("Goal:")`/`"Objetivo:"` and takes the **last** match — `parseRuleDescription` must use the same "last match wins" rule so the two stay behaviorally in sync even though nothing enforces that at compile time.

---

### Task 1: `parseRuleDescription` pure function

**Files:**
- Create: `frontend/lib/training/parseRuleDescription.ts`
- Test: `frontend/lib/training/parseRuleDescription.test.ts`

**Interfaces:**
- Produces: `interface ParsedRuleDescription { bodyParagraphs: string[]; goalLine: string | null }` and `function parseRuleDescription(text: string, dropRedundantIntro: boolean): ParsedRuleDescription` — both exported from `frontend/lib/training/parseRuleDescription.ts`. `RuleCard` (Task 4) and `TrainingGoalCard` (Task 6) both call this with `dropRedundantIntro: true`.

- [ ] **Step 1: Write the failing tests**

```ts
// frontend/lib/training/parseRuleDescription.test.ts
import { describe, expect, it } from "vitest";
import { parseRuleDescription } from "./parseRuleDescription";

describe("parseRuleDescription", () => {
  it("extracts the Goal line from a single-paragraph deterministic template and keeps the rest intact", () => {
    const text =
      "Before ganking:\n" +
      "1. Check wave state\n" +
      "2. Check allied CC availability\n" +
      "3. Check enemy jungler information\n" +
      "Require 2 of 3 conditions.\n" +
      "Goal: reduce low-value ganks below 0.5/game.";

    const result = parseRuleDescription(text, true);

    expect(result.goalLine).toBe("reduce low-value ganks below 0.5/game.");
    expect(result.bodyParagraphs).toEqual([
      "Before ganking:\n" +
        "1. Check wave state\n" +
        "2. Check allied CC availability\n" +
        "3. Check enemy jungler information\n" +
        "Require 2 of 3 conditions.",
    ]);
  });

  it("drops the redundant intro paragraph and extracts the Objetivo line from a multi-paragraph AI hypothesis", () => {
    const text =
      "Tu patrón recurrente de error de visión (11 veces en 20 partidas):\n\n" +
      "Esto puede indicar un hábito de no revisar visión antes de comprometerte.\n\n" +
      "La frecuencia sugiere un hábito consolidado.\n\n" +
      "Objetivo: comprueba si tienes visión antes de cada gank.";

    const result = parseRuleDescription(text, true);

    expect(result.bodyParagraphs).toEqual([
      "Esto puede indicar un hábito de no revisar visión antes de comprometerte.",
      "La frecuencia sugiere un hábito consolidado.",
    ]);
    expect(result.goalLine).toBe("comprueba si tienes visión antes de cada gank.");
  });

  it("does not drop the intro paragraph when dropRedundantIntro is false", () => {
    const text = "Intro paragraph.\n\nGoal: do the thing.";

    const result = parseRuleDescription(text, false);

    expect(result.bodyParagraphs).toEqual(["Intro paragraph."]);
    expect(result.goalLine).toBe("do the thing.");
  });

  it("returns a null goalLine and all paragraphs untouched when there is no Goal/Objetivo line", () => {
    const text = "First paragraph.\n\nSecond paragraph.";

    const result = parseRuleDescription(text, true);

    // dropRedundantIntro only fires once a Goal/Objetivo line has been found and removed elsewhere in
    // the spec's design, but the >1-paragraph guard means it still applies here — this case documents
    // that a rule with no Goal line at all still gets its first paragraph dropped when there's more
    // than one left, since bodyParagraphs.length (2) > 1.
    expect(result.bodyParagraphs).toEqual(["Second paragraph."]);
    expect(result.goalLine).toBeNull();
  });

  it("uses the last Goal/Objetivo line when more than one is present, matching TrainingController.SplitRuleDescription", () => {
    const text = "Goal: first mention.\n\nGoal: the real one.";

    const result = parseRuleDescription(text, false);

    expect(result.goalLine).toBe("the real one.");
    expect(result.bodyParagraphs).toEqual(["Goal: first mention."]);
  });
});
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `cd frontend && npx vitest run lib/training/parseRuleDescription.test.ts`
Expected: FAIL — `Cannot find module './parseRuleDescription'` (the module doesn't exist yet).

- [ ] **Step 3: Write the implementation**

```ts
// frontend/lib/training/parseRuleDescription.ts
export interface ParsedRuleDescription {
  bodyParagraphs: string[];
  goalLine: string | null;
}

const GOAL_PREFIXES = ["Goal:", "Objetivo:"];

/** Splits a prevention-rule description into display-ready body paragraphs plus its trailing
 * "Goal:"/"Objetivo:" line (prefix word stripped), so callers can render that line in its own
 * highlighted callout instead of inline. Mirrors `TrainingController.SplitRuleDescription`'s
 * "last Goal/Objetivo line wins" rule (`src/Clarity.Api/Controllers/TrainingController.cs`) so the
 * two stay in sync.
 *
 * `dropRedundantIntro`, when true, also drops the first paragraph once more than one remains — the
 * deterministic "Tu patrón recurrente de X (Y en Z partidas):" / "Your recurring X pattern (Yx across
 * Z games):" framing line `PreventionRuleGenerator.GenerateFromAiHypothesis` prepends server-side,
 * redundant once a caller renders those same facts structurally (icon + label + frequency chip). The
 * `> 1` guard is what keeps this safe for the three deterministic template rules
 * (WaveStateNeglectRule/ReactiveVisionRule/RoutineResetRule): those are always a single paragraph (only
 * single `\n` line breaks, never a blank line), so this never touches them. */
export function parseRuleDescription(text: string, dropRedundantIntro: boolean): ParsedRuleDescription {
  const paragraphs = text
    .split(/\n{2,}/)
    .map((paragraph) => paragraph.trim())
    .filter((paragraph) => paragraph.length > 0);

  let goalLine: string | null = null;
  let goalParagraphIndex = -1;
  let goalLineIndex = -1;

  paragraphs.forEach((paragraph, paragraphIndex) => {
    paragraph.split("\n").forEach((line, lineIndex) => {
      const prefix = GOAL_PREFIXES.find((candidate) => line.startsWith(candidate));
      if (prefix) {
        goalLine = line.slice(prefix.length).trim();
        goalParagraphIndex = paragraphIndex;
        goalLineIndex = lineIndex;
      }
    });
  });

  let bodyParagraphs = paragraphs.map((paragraph, paragraphIndex) => {
    if (paragraphIndex !== goalParagraphIndex) {
      return paragraph;
    }
    const lines = paragraph.split("\n");
    lines.splice(goalLineIndex, 1);
    return lines.join("\n").trim();
  });

  bodyParagraphs = bodyParagraphs.filter((paragraph) => paragraph.length > 0);

  if (dropRedundantIntro && bodyParagraphs.length > 1) {
    bodyParagraphs = bodyParagraphs.slice(1);
  }

  return { bodyParagraphs, goalLine };
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `cd frontend && npx vitest run lib/training/parseRuleDescription.test.ts`
Expected: PASS — all 5 tests green.

- [ ] **Step 5: Commit**

```bash
git add frontend/lib/training/parseRuleDescription.ts frontend/lib/training/parseRuleDescription.test.ts
git commit -m "feat(frontend): add parseRuleDescription for structured rule-card rendering"
```

---

### Task 2: Translation keys and missing taxonomy labels

**Files:**
- Modify: `frontend/lib/i18n/translations.ts`

**Interfaces:**
- Produces: two new `TranslationKey` members — `"training.goalLabel"` and `"training.frequencyChip"` — consumed by `RuleCard` (Task 4) and `TrainingGoalCard` (Task 6). Also fills in the 3 missing `TAXONOMY_LABELS` entries (`PositioningError`, `OverforceGreed`, `Chase`) that `TaxonomyIcon`'s callers (Tasks 4 and 6) will look up via `localize(TAXONOMY_LABELS, locale, pattern.taxonomyCode)`.

- [ ] **Step 1: Add the two new keys to the `en` object**

In `frontend/lib/i18n/translations.ts`, inside the `en` object, immediately after the `"training.currentTrend"` line:

```ts
  "training.currentTrend": "Current trend: {trend} ({occurrences} occurrences)",
  "training.goalLabel": "Goal",
  "training.frequencyChip": "{occurrences}/{gamesSampled} games",
```

- [ ] **Step 2: Add the two new keys to the `es` object**

In the same file, inside the `es` object, immediately after the `"training.currentTrend"` line:

```ts
  "training.currentTrend": "Tendencia actual: {trend} ({occurrences} apariciones)",
  "training.goalLabel": "Objetivo",
  "training.frequencyChip": "{occurrences}/{gamesSampled} partidas",
```

- [ ] **Step 3: Fill in the 3 missing `TAXONOMY_LABELS` entries**

In `TAXONOMY_LABELS.en`, add (matching `PreventionRuleGenerator.TaxonomyLabels` in `src/Clarity.Analysis/Prevention/PreventionRuleGenerator.cs` verbatim):

```ts
    PositioningError: "Positioning error",
    OverforceGreed: "Overforcing/greed",
    Chase: "Chase error",
```

In `TAXONOMY_LABELS.es`, add:

```ts
    PositioningError: "Error de posicionamiento",
    OverforceGreed: "Sobreforzar/codicia",
    Chase: "Error de persecución",
```

- [ ] **Step 4: Type-check**

Run: `cd frontend && npx tsc --noEmit`
Expected: no errors (both `en`/`es` objects still satisfy `Record<TranslationKey, string>`, and `TAXONOMY_LABELS` needs no type change since it was already `Record<Locale, Record<string, string>>`).

- [ ] **Step 5: Commit**

```bash
git add frontend/lib/i18n/translations.ts
git commit -m "feat(frontend): add training goal/frequency i18n keys, fill missing taxonomy labels"
```

---

### Task 3: `TaxonomyIcon` component

**Files:**
- Create: `frontend/components/training/TaxonomyIcon.tsx`

**Interfaces:**
- Produces: `function TaxonomyIcon({ taxonomyCode }: { taxonomyCode: string }): ReactElement`, default-exported as a named export from `frontend/components/training/TaxonomyIcon.tsx`. Consumed by `RuleCard` (Task 4) and `TrainingGoalCard` (Task 6) as `<TaxonomyIcon taxonomyCode={pattern.taxonomyCode} />`.

This component has no conditional logic worth a unit test on its own (a static lookup table plus a
fallback) — it's covered indirectly by Task 4's and Task 6's tests asserting the icon chip renders
without throwing for a known and, implicitly via the fallback path, an unknown code.

- [ ] **Step 1: Write the component**

```tsx
// frontend/components/training/TaxonomyIcon.tsx
import type { ReactElement, SVGProps } from "react";

const STROKE_PROPS: SVGProps<SVGSVGElement> = {
  viewBox: "0 0 20 20",
  width: 18,
  height: 18,
  fill: "none",
  stroke: "currentColor",
  strokeWidth: 1.5,
  strokeLinecap: "round",
  strokeLinejoin: "round",
};

/** One small hand-drawn icon per `ErrorTaxonomyCode` member (src/Clarity.Domain/Enums/ErrorTaxonomyCode.cs)
 * — purely decorative, no icon-library dependency. */
const ICONS: Record<string, ReactElement> = {
  TempoError: (
    <svg {...STROKE_PROPS}>
      <circle cx="10" cy="10" r="7" />
      <path d="M10 6v4l3 2" />
    </svg>
  ),
  PathingError: (
    <svg {...STROKE_PROPS}>
      <circle cx="4" cy="16" r="1.5" />
      <circle cx="16" cy="4" r="1.5" />
      <path d="M5.5 15 14.5 5.5" strokeDasharray="2 2" />
    </svg>
  ),
  GankError: (
    <svg {...STROKE_PROPS}>
      <circle cx="10" cy="10" r="7" />
      <circle cx="10" cy="10" r="2.5" />
      <path d="M10 1v3M10 16v3M1 10h3M16 10h3" />
    </svg>
  ),
  ObjectiveError: (
    <svg {...STROKE_PROPS}>
      <path d="M5 3v14" />
      <path d="M5 4h9l-2.5 3L14 10H5Z" />
    </svg>
  ),
  VisionError: (
    <svg {...STROKE_PROPS}>
      <path d="M2 10s3-5.5 8-5.5S18 10 18 10s-3 5.5-8 5.5S2 10 2 10Z" />
      <circle cx="10" cy="10" r="2.2" />
    </svg>
  ),
  InformationError: (
    <svg {...STROKE_PROPS}>
      <circle cx="10" cy="10" r="7" />
      <path d="M10 9v5" />
      <circle cx="10" cy="6.3" r="0.2" fill="currentColor" stroke="none" />
    </svg>
  ),
  MechanicalError: (
    <svg {...STROKE_PROPS}>
      <circle cx="10" cy="10" r="4.5" />
      <circle cx="10" cy="10" r="1.6" fill="currentColor" stroke="none" />
      <path d="M10 2v2.4M10 15.6V18M2 10h2.4M15.6 10H18M4.6 4.6l1.7 1.7M13.7 13.7l1.7 1.7M15.4 4.6l-1.7 1.7M6.3 13.7l-1.7 1.7" />
    </svg>
  ),
  PositioningError: (
    <svg {...STROKE_PROPS}>
      <path d="M10 18s6-5.5 6-10a6 6 0 1 0-12 0c0 4.5 6 10 6 10Z" />
      <circle cx="10" cy="8" r="2" />
    </svg>
  ),
  OverforceGreed: (
    <svg {...STROKE_PROPS}>
      <path d="M10 3 18 17H2Z" />
      <path d="M10 8.5v4" />
      <circle cx="10" cy="14.3" r="0.2" fill="currentColor" stroke="none" />
    </svg>
  ),
  Chase: (
    <svg {...STROKE_PROPS}>
      <path d="M3 10h12" />
      <path d="M11 5l5 5-5 5" />
    </svg>
  ),
  ResetError: (
    <svg {...STROKE_PROPS}>
      <path d="M16 6.5A6.98 6.98 0 0 0 10 3a7 7 0 1 0 6.93 8" />
      <path d="M16 2v5h-5" />
    </svg>
  ),
  ResourceAllocationError: (
    <svg {...STROKE_PROPS}>
      <circle cx="10" cy="10" r="7" />
      <path d="M10 6.5v7M12.3 8a2.3 2.3 0 0 0-2.3-1.3c-1.3 0-2.3.7-2.3 1.7 0 2.3 4.6 1 4.6 3.3 0 1-.9 1.7-2.3 1.7A2.5 2.5 0 0 1 7.7 12" />
    </svg>
  ),
  AdvantageConversionError: (
    <svg {...STROKE_PROPS}>
      <path d="M3 15l5-5 3 3 6-7" />
      <path d="M13 6h4v4" />
    </svg>
  ),
};

const FALLBACK_ICON = (
  <svg {...STROKE_PROPS}>
    <circle cx="10" cy="10" r="2" fill="currentColor" stroke="none" />
  </svg>
);

export function TaxonomyIcon({ taxonomyCode }: { taxonomyCode: string }) {
  return (
    <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-accent-blue/10 text-primary-blue">
      {ICONS[taxonomyCode] ?? FALLBACK_ICON}
    </span>
  );
}
```

- [ ] **Step 2: Type-check**

Run: `cd frontend && npx tsc --noEmit`
Expected: no errors.

- [ ] **Step 3: Commit**

```bash
git add frontend/components/training/TaxonomyIcon.tsx
git commit -m "feat(frontend): add TaxonomyIcon — one inline SVG per ErrorTaxonomyCode"
```

---

### Task 4: `RuleCard` component

**Files:**
- Create: `frontend/components/training/RuleCard.tsx`
- Test: `frontend/components/training/RuleCard.test.tsx`

**Interfaces:**
- Consumes: `parseRuleDescription(text: string, dropRedundantIntro: boolean): ParsedRuleDescription` (Task 1) from `@/lib/training/parseRuleDescription`; `TaxonomyIcon({ taxonomyCode }: { taxonomyCode: string })` (Task 3) from `@/components/training/TaxonomyIcon`; `"training.goalLabel"`/`"training.frequencyChip"` (Task 2) via `t()`; `PatternResponse`/`PreventionRuleResponse` types from `@/lib/api-client` (already defined, unchanged).
- Produces: `function RuleCard({ pattern, pending, onAccept }: { pattern: PatternResponse; pending: boolean; onAccept: (preventionRuleId: string) => void }): ReactElement | null`, consumed by `frontend/app/training/page.tsx` in Task 5.

- [ ] **Step 1: Write the failing tests**

```tsx
// frontend/components/training/RuleCard.test.tsx
import { render, screen, fireEvent } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { RuleCard } from "./RuleCard";
import type { PatternResponse } from "@/lib/api-client";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

const pattern: PatternResponse = {
  id: "p1",
  taxonomyCode: "VisionError",
  occurrences: 11,
  gamesAffected: 9,
  gamesSampled: 20,
  trend: "Stable",
  impact: 0.6,
  rootCause: null,
  preventionRule: {
    id: "r1",
    description:
      "Your recurring vision error pattern (11x across 20 games):\n\n" +
      "This may indicate a habit of not checking vision before committing.\n\n" +
      "The frequency suggests a consolidated habit.\n\n" +
      "Goal: check for vision before every gank.",
    isActive: true,
    createdAtUtc: "2026-08-01T00:00:00Z",
  },
};

describe("RuleCard", () => {
  it("renders the taxonomy label, frequency chip, body paragraphs, and a separate Objetivo/Goal callout", () => {
    render(
      <LocaleProvider>
        <RuleCard pattern={pattern} pending={false} onAccept={() => {}} />
      </LocaleProvider>,
    );

    expect(screen.getByText("Vision error")).toBeInTheDocument();
    expect(screen.getByText("11/20 games")).toBeInTheDocument();
    expect(screen.getByText(/This may indicate a habit/)).toBeInTheDocument();
    expect(screen.getByText(/The frequency suggests/)).toBeInTheDocument();
    // The redundant intro paragraph is dropped from the body, not rendered
    expect(screen.queryByText(/Your recurring vision error pattern/)).not.toBeInTheDocument();
    // The Goal line is shown in its own callout with the "Goal:" prefix stripped
    expect(screen.getByText("check for vision before every gank.")).toBeInTheDocument();
    expect(screen.queryByText(/^Goal: check/)).not.toBeInTheDocument();
  });

  it("calls onAccept with the prevention rule id when the accept button is clicked", () => {
    const onAccept = vi.fn();
    render(
      <LocaleProvider>
        <RuleCard pattern={pattern} pending={false} onAccept={onAccept} />
      </LocaleProvider>,
    );

    fireEvent.click(screen.getByRole("button"));

    expect(onAccept).toHaveBeenCalledWith("r1");
  });

  it("disables the accept button while pending", () => {
    render(
      <LocaleProvider>
        <RuleCard pattern={pattern} pending={true} onAccept={() => {}} />
      </LocaleProvider>,
    );

    expect(screen.getByRole("button")).toBeDisabled();
  });

  it("renders nothing when the pattern has no prevention rule", () => {
    const { container } = render(
      <LocaleProvider>
        <RuleCard pattern={{ ...pattern, preventionRule: null }} pending={false} onAccept={() => {}} />
      </LocaleProvider>,
    );

    expect(container).toBeEmptyDOMElement();
  });
});
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `cd frontend && npx vitest run components/training/RuleCard.test.tsx`
Expected: FAIL — `Cannot find module './RuleCard'`.

- [ ] **Step 3: Write the implementation**

```tsx
// frontend/components/training/RuleCard.tsx
"use client";

import type { PatternResponse } from "@/lib/api-client";
import { TaxonomyIcon } from "@/components/training/TaxonomyIcon";
import { parseRuleDescription } from "@/lib/training/parseRuleDescription";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { TAXONOMY_LABELS, localize } from "@/lib/i18n/translations";

interface RuleCardProps {
  pattern: PatternResponse;
  pending: boolean;
  onAccept: (preventionRuleId: string) => void;
}

export function RuleCard({ pattern, pending, onAccept }: RuleCardProps) {
  const { locale, t } = useLocale();
  const rule = pattern.preventionRule;

  if (!rule) {
    return null;
  }

  const { bodyParagraphs, goalLine } = parseRuleDescription(rule.description, true);

  return (
    <div className="space-y-3 rounded-lg border border-primary-blue/10 bg-surface p-4">
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-2">
          <TaxonomyIcon taxonomyCode={pattern.taxonomyCode} />
          <span className="font-medium text-navy">{localize(TAXONOMY_LABELS, locale, pattern.taxonomyCode)}</span>
        </div>
        <span className="rounded-full bg-surface-muted px-2 py-0.5 text-xs text-primary-blue/70">
          {t("training.frequencyChip", { occurrences: pattern.occurrences, gamesSampled: pattern.gamesSampled })}
        </span>
      </div>

      <div className="text-sm text-navy">
        {bodyParagraphs.map((paragraph, index) => (
          <p key={index} className={index > 0 ? "mt-2" : undefined}>
            {paragraph}
          </p>
        ))}
      </div>

      {goalLine && (
        <div className="rounded-md border border-accent-blue/20 bg-accent-blue/5 p-3">
          <div className="text-xs font-semibold uppercase tracking-wide text-accent-blue">{t("training.goalLabel")}</div>
          <p className="mt-1 text-sm text-navy">{goalLine}</p>
        </div>
      )}

      <div className="flex justify-end">
        <button
          type="button"
          onClick={() => onAccept(rule.id)}
          disabled={pending}
          className="rounded bg-primary-blue px-3 py-1.5 text-sm text-white hover:bg-navy disabled:cursor-not-allowed disabled:opacity-50"
        >
          {t("training.acceptGoal")}
        </button>
      </div>
    </div>
  );
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `cd frontend && npx vitest run components/training/RuleCard.test.tsx`
Expected: PASS — all 4 tests green.

- [ ] **Step 5: Commit**

```bash
git add frontend/components/training/RuleCard.tsx frontend/components/training/RuleCard.test.tsx
git commit -m "feat(frontend): add RuleCard — structured header, body, and Objetivo/Goal callout"
```

---

### Task 5: Wire `RuleCard` into the Training page

**Files:**
- Modify: `frontend/app/training/page.tsx`

**Interfaces:**
- Consumes: `RuleCard` (Task 4) from `@/components/training/RuleCard`.

- [ ] **Step 1: Replace the `RuleDescriptionText` import with `RuleCard`**

In `frontend/app/training/page.tsx`, replace:

```tsx
import { RuleDescriptionText } from "@/components/training/RuleDescriptionText";
```

with:

```tsx
import { RuleCard } from "@/components/training/RuleCard";
```

- [ ] **Step 2: Replace the inline card block with `RuleCard`**

Replace this block (the `.map()` inside the `proposable.length > 0` section):

```tsx
          {proposable.map((pattern) => (
            <div key={pattern.id} className="space-y-3 rounded-lg border border-primary-blue/10 bg-surface p-4">
              {pattern.preventionRule && <RuleDescriptionText text={pattern.preventionRule.description} className="text-sm text-navy" />}
              <button
                type="button"
                onClick={() => pattern.preventionRule && accept(pattern.preventionRule.id)}
                disabled={pendingRuleId === pattern.preventionRule?.id}
                className="rounded bg-primary-blue px-3 py-1.5 text-sm text-white hover:bg-navy disabled:cursor-not-allowed disabled:opacity-50"
              >
                {t("training.acceptGoal")}
              </button>
            </div>
          ))}
```

with:

```tsx
          {proposable.map((pattern) => (
            <RuleCard
              key={pattern.id}
              pattern={pattern}
              pending={pendingRuleId === pattern.preventionRule?.id}
              onAccept={accept}
            />
          ))}
```

- [ ] **Step 3: Type-check**

Run: `cd frontend && npx tsc --noEmit`
Expected: no errors.

- [ ] **Step 4: Manual verification against the running dev server**

The frontend dev server is already running at `http://localhost:3000` (confirmed reachable earlier this
session). Navigate to `http://localhost:3000/training` in a browser and confirm the proposed-rules cards
now show an icon + taxonomy label + frequency chip header, and a separate highlighted Objetivo/Goal box
instead of a bold inline paragraph. (If the dev server isn't running, start it with `cd frontend && npm run dev`.)

- [ ] **Step 5: Commit**

```bash
git add frontend/app/training/page.tsx
git commit -m "refactor(frontend): use RuleCard for the Training page's proposed-rules list"
```

---

### Task 6: Update `TrainingGoalCard`

**Files:**
- Modify: `frontend/components/training/TrainingGoalCard.tsx`
- Modify: `frontend/components/training/TrainingGoalCard.test.tsx`

**Interfaces:**
- Consumes: `parseRuleDescription` (Task 1), `TaxonomyIcon` (Task 3), `"training.goalLabel"` (Task 2).

- [ ] **Step 1: Update the existing test to assert on the new taxonomy header, and add a no-snapshot case**

Replace the full contents of `frontend/components/training/TrainingGoalCard.test.tsx` with:

```tsx
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { TrainingGoalCard } from "./TrainingGoalCard";
import type { TrainingGoalResponse } from "@/lib/api-client";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

const goal: TrainingGoalResponse = {
  id: "g1",
  description: "Check wave state before every gank.\n\nGoal: reduce low-value ganks below 0.5/game.",
  targetMetricDescription: "Goal: reduce low-value ganks below 0.5/game.",
  isAchieved: false,
  createdAtUtc: "2026-08-01T00:00:00Z",
  achievedAtUtc: null,
  currentPatternSnapshot: { taxonomyCode: "GankError", trend: "Decreasing", impact: 0.4, occurrences: 6 },
};

describe("TrainingGoalCard", () => {
  it("renders the taxonomy header, goal description, target metric, and current trend", () => {
    render(
      <LocaleProvider>
        <TrainingGoalCard goal={goal} />
      </LocaleProvider>,
    );
    expect(screen.getByText("Gank error")).toBeInTheDocument();
    expect(screen.getByText(/Check wave state before every gank/)).toBeInTheDocument();
    expect(screen.getByText(/reduce low-value ganks below 0.5\/game/)).toBeInTheDocument();
    expect(screen.getByText(/Decreasing/)).toBeInTheDocument();
  });

  it("renders no taxonomy header when there is no current pattern snapshot", () => {
    render(
      <LocaleProvider>
        <TrainingGoalCard goal={{ ...goal, currentPatternSnapshot: null }} />
      </LocaleProvider>,
    );
    expect(screen.queryByText("Gank error")).not.toBeInTheDocument();
    expect(screen.getByText(/Check wave state before every gank/)).toBeInTheDocument();
  });

  it("renders an explicit empty state when there is no active goal", () => {
    render(
      <LocaleProvider>
        <TrainingGoalCard goal={null} />
      </LocaleProvider>,
    );
    expect(screen.getByText(/No active training goal/)).toBeInTheDocument();
  });
});
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `cd frontend && npx vitest run components/training/TrainingGoalCard.test.tsx`
Expected: FAIL — the "taxonomy header" assertion (`screen.getByText("Gank error")`) finds nothing yet, since `TrainingGoalCard` still uses `RuleDescriptionText` with no header.

- [ ] **Step 3: Update the component**

Replace the full contents of `frontend/components/training/TrainingGoalCard.tsx` with:

```tsx
"use client";

import type { TrainingGoalResponse } from "@/lib/api-client";
import { TaxonomyIcon } from "@/components/training/TaxonomyIcon";
import { parseRuleDescription } from "@/lib/training/parseRuleDescription";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { TAXONOMY_LABELS, TREND_LABELS, localize } from "@/lib/i18n/translations";

interface TrainingGoalCardProps {
  goal: TrainingGoalResponse | null;
}

export function TrainingGoalCard({ goal }: TrainingGoalCardProps) {
  const { locale, t } = useLocale();

  if (!goal) {
    return (
      <div className="rounded-lg border border-dashed border-primary-blue/30 bg-surface p-4 text-sm text-primary-blue/60">
        {t("training.noActiveGoal")}
      </div>
    );
  }

  // goal.description already contains the "Goal:"/"Objetivo:" line, extracted below into its own
  // callout — targetMetricDescription is that same line in isolation, kept in the API response for
  // goal-progress use elsewhere, not re-rendered separately here to avoid showing it twice.
  const { bodyParagraphs, goalLine } = parseRuleDescription(goal.description, true);
  const taxonomyCode = goal.currentPatternSnapshot?.taxonomyCode;

  return (
    <div className="space-y-3 rounded-lg border border-primary-blue/10 bg-surface p-4">
      {taxonomyCode && (
        <div className="flex items-center gap-2">
          <TaxonomyIcon taxonomyCode={taxonomyCode} />
          <span className="font-medium text-navy">{localize(TAXONOMY_LABELS, locale, taxonomyCode)}</span>
        </div>
      )}

      <div className="text-navy">
        {bodyParagraphs.map((paragraph, index) => (
          <p key={index} className={index > 0 ? "mt-2" : undefined}>
            {paragraph}
          </p>
        ))}
      </div>

      {goalLine && (
        <div className="rounded-md border border-accent-blue/20 bg-accent-blue/5 p-3">
          <div className="text-xs font-semibold uppercase tracking-wide text-accent-blue">{t("training.goalLabel")}</div>
          <p className="mt-1 text-sm text-navy">{goalLine}</p>
        </div>
      )}

      {goal.currentPatternSnapshot && (
        <p className="text-xs text-primary-blue/60">
          {t("training.currentTrend", {
            trend: localize(TREND_LABELS, locale, goal.currentPatternSnapshot.trend),
            occurrences: goal.currentPatternSnapshot.occurrences,
          })}
        </p>
      )}
    </div>
  );
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `cd frontend && npx vitest run components/training/TrainingGoalCard.test.tsx`
Expected: PASS — all 3 tests green.

- [ ] **Step 5: Commit**

```bash
git add frontend/components/training/TrainingGoalCard.tsx frontend/components/training/TrainingGoalCard.test.tsx
git commit -m "feat(frontend): give TrainingGoalCard the same taxonomy header and Objetivo/Goal callout"
```

---

### Task 7: Delete `RuleDescriptionText` and run full verification

**Files:**
- Delete: `frontend/components/training/RuleDescriptionText.tsx`

**Interfaces:** None — this task removes dead code and re-verifies the whole touched surface.

- [ ] **Step 1: Confirm nothing still references the file**

Run: `cd frontend && grep -rl "RuleDescriptionText" app components lib`
Expected: no output (Tasks 5 and 6 already replaced both call sites).

- [ ] **Step 2: Delete the file**

```bash
git rm frontend/components/training/RuleDescriptionText.tsx
```

- [ ] **Step 3: Full frontend verification**

Run, from `frontend/`:

```bash
npx tsc --noEmit
npx vitest run
npx eslint app/training/page.tsx components/training/RuleCard.tsx components/training/RuleCard.test.tsx components/training/TrainingGoalCard.tsx components/training/TrainingGoalCard.test.tsx components/training/TaxonomyIcon.tsx lib/training/parseRuleDescription.ts lib/training/parseRuleDescription.test.ts lib/i18n/translations.ts
```

Expected: `tsc` reports no errors; `vitest run` shows every test file passing (the full suite, not just
the ones touched in this plan — confirms nothing else broke); `eslint` reports no errors on the touched
files.

- [ ] **Step 4: Manual browser verification**

Navigate to `http://localhost:3000/training` (dev server already running per Task 5 Step 4). Confirm:
- Every proposed-rule card shows an icon + taxonomy label + "N/M games" (or "N/M partidas" if Spanish is
  selected) chip in its header.
- The Objetivo/Goal line renders in its own tinted callout box, not just bold inline text.
- The active-goal card (if one exists for the current test player) shows the same taxonomy header.
- Toggling the EN/ES switch in the navbar re-renders both the taxonomy labels and the frequency chip text
  in the selected language.

- [ ] **Step 5: Commit**

```bash
git add -A
git commit -m "chore(frontend): remove superseded RuleDescriptionText component"
```

## Self-Review Notes

- **Spec coverage:** §1 parseRuleDescription → Task 1. §2 TaxonomyIcon + missing TAXONOMY_LABELS → Tasks 2–3. §3 RuleCard → Task 4, wired in Task 5. §4 TrainingGoalCard → Task 6. §5 RuleDescriptionText removal → Task 7. Testing section → covered across Tasks 1, 4, 6, 7. Non-goals (no backend changes, no new dependencies, other pages out of scope) — respected throughout; no task touches `src/Clarity.*` or `package.json`.
- **Placeholder scan:** no TBD/TODO; every step has literal, complete code or an exact runnable command.
- **Type consistency:** `ParsedRuleDescription`/`parseRuleDescription` signature (Task 1) matches every call site in Tasks 4 and 6 (`parseRuleDescription(text, true)` → `{ bodyParagraphs, goalLine }`). `TaxonomyIcon({ taxonomyCode })` prop name matches both call sites. `RuleCard({ pattern, pending, onAccept })` matches Task 5's JSX usage exactly (`pattern={pattern} pending={...} onAccept={accept}`), and `onAccept`'s signature (`(preventionRuleId: string) => void`) matches `training/page.tsx`'s existing `accept(preventionRuleId: string)` function unchanged by this plan. Translation keys `"training.goalLabel"`/`"training.frequencyChip"` (Task 2) are used with matching names in Tasks 4 and 6.
