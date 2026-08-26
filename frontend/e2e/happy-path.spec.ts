// frontend/e2e/happy-path.spec.ts
import { test, expect } from "@playwright/test";

const SEEDED_MATCH_ID = "44444444-4444-4444-4444-444444444444";

test("dashboard → match report → timeline click → champion recommendations", async ({ page }) => {
  await page.goto("/dashboard");
  await expect(page.getByRole("heading", { name: "Dashboard" })).toBeVisible();
  // Only one match is seeded — real insufficient-data state, not a mock.
  //
  // Adjusted from the brief: `InsufficientDataNotice` ("Not enough matches analyzed yet"),
  // gated on `!patterns.data.isAvailable`, can never render for this (or any) seeded player who
  // has a PlayerProfile row. PlayerController.GetPatterns's `isAvailable` only reflects "does a
  // PlayerProfile exist" (IPatternRepository.GetPlayerProfileIdAsync) — the real 10-match minimum
  // is enforced only on the write path (PatternEngine, via PlayerAnalysisRunner/the Worker), never
  // re-checked on read. Confirmed directly: GET /api/v1/player/patterns against this seed returns
  // isAvailable: true. This is a genuine, pre-existing defect (dashboard/page.tsx and/or
  // PlayerController's contract), out of this task's scope to fix — see task-8-report.md. The
  // "Top strength" stat IS gated by a real, live minimum-sample check
  // (PatternEngine.ComputeStrengthPatterns, via GET /api/v1/player/strengths, confirmed returning
  // isAvailable: false for this seed), so it's asserted here instead as the real, reachable
  // instance of the required edge case.
  await expect(page.getByText("not enough data yet")).toBeVisible();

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
