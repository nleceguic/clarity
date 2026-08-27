// frontend/e2e/happy-path.spec.ts
import { test, expect } from "@playwright/test";

const SEEDED_MATCH_ID = "44444444-4444-4444-4444-444444444444";

test("dashboard → match report → timeline click → champion recommendations", async ({ page }) => {
  // Phase 18: the app now requires a real login — logs in as the seeded E2E player (seed.sql)
  // rather than relying on the retired X-Player-Id dev-mode header.
  await page.goto("/login");
  await page.getByLabel("Email").fill("e2e-dev-player@test.clarity.dev");
  await page.getByLabel("Password").fill("correct-horse-battery-staple");
  await page.getByRole("button", { name: "Log in" }).click();

  await expect(page).toHaveURL(/\/dashboard$/);
  await expect(page.getByRole("heading", { name: "Dashboard" })).toBeVisible();
  // Only one match is seeded — real insufficient-data state, not a mock.
  //
  // `InsufficientDataNotice` gated on `!patterns.data.isAvailable` (PlayerController.GetPatterns's
  // `isAvailable` only reflects "does a PlayerProfile exist", not the real 10-match minimum) can
  // never render for this (or any) seeded player who has a PlayerProfile row. The real, reachable
  // instance of the spec-required "not enough matches analyzed" edge case is gated on
  // `!strengths.data.isAvailable` (PatternEngine.ComputeStrengthPatterns, via
  // GET /api/v1/player/strengths, confirmed returning isAvailable: false for this seed) — asserted
  // here on its precise rendered copy, including the real gamesSampled/minimumRequired numbers.
  await expect(
    page.getByText("Not enough matches analyzed yet for strength patterns — 1 of 10 matches analyzed."),
  ).toBeVisible();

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
