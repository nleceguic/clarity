// frontend/e2e/happy-path.spec.ts
import { test, expect } from "@playwright/test";

const SEEDED_MATCH_ID = "44444444-4444-4444-4444-444444444444";

test("login with return URL → focus → matches → match report → patterns → champions", async ({ page }) => {
  // `next dev` compiles each of the six routes on first request.
  test.setTimeout(120_000);

  // Signed out, a deep link goes to /login and comes back after logging in as the seeded player (seed.sql).
  await page.goto("/matches");
  await expect(page).toHaveURL(/\/login\?next=%2Fmatches$/);
  await expect(page.getByRole("navigation")).toHaveCount(0);
  await page.getByLabel("Email").fill("e2e-dev-player@test.clarity.dev");
  await page.getByLabel("Password").fill("correct-horse-battery-staple");
  await page.getByRole("button", { name: "Log in" }).click();

  await expect(page).toHaveURL(/\/matches$/);
  const nav = page.getByRole("navigation", { name: "Main navigation" });
  await expect(nav.getByRole("link", { name: "Matches" })).toHaveAttribute("aria-current", "page");
  await expect(page.getByRole("heading", { name: "Matches" })).toBeVisible();

  // The user menu shows the display name the API returned at login and the linked Riot ID.
  await expect(page.getByText("E2E Dev Player")).toBeVisible();
  await expect(page.getByText("E2EDev#EUW")).toBeVisible();

  const matchCard = page.getByRole("link", { name: /Lee Sin/ });
  await expect(matchCard).toContainText("Defeat");
  await expect(matchCard).toContainText("30 min");
  await expect(matchCard).toContainText("2 decisions");
  await expect(matchCard).toContainText("1 Good");
  await expect(matchCard).toContainText("1 Bad");
  await expect(matchCard).toContainText("High confidence · 78%");
  await matchCard.click();

  await expect(page).toHaveURL(new RegExp(`/matches/${SEEDED_MATCH_ID}$`));
  await expect(nav.getByRole("link", { name: "Matches" })).toHaveAttribute("aria-current", "page");
  await expect(page.getByRole("heading", { name: /Defeat/ })).toBeVisible();
  await expect(page.getByText("Bad").first()).toBeVisible();

  const gankMarker = page.getByRole("button", { name: /10:00 — Gank/ });
  await expect(gankMarker).toBeVisible();
  await gankMarker.click();
  await expect(page.locator("#decision-55555555-5555-5555-5555-555555555551")).toHaveClass(/border-accent-blue/);

  // Old routes redirect to their replacements.
  await page.goto("/dashboard");
  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByRole("heading", { name: "Your focus" })).toBeVisible();
  await expect(nav.getByRole("link", { name: "Your focus" })).toHaveAttribute("aria-current", "page");
  // Only one match is seeded: the strengths endpoint reports the real insufficient-data state
  // (PatternEngine.ComputeStrengthPatterns), so its notice renders with the real counts.
  await expect(
    page.getByText("Not enough matches analyzed yet for strength patterns — 1 of 10 matches analyzed."),
  ).toBeVisible();

  await page.goto("/training");
  await expect(page).toHaveURL(/\/patterns$/);
  await expect(page.getByRole("heading", { name: "Patterns" })).toBeVisible();

  await nav.getByRole("link", { name: "Champions" }).click();
  await expect(page).toHaveURL(/\/champions$/);
  await expect(page.getByText("BEST FIT")).toBeVisible();
  await expect(page.getByText("POTENTIAL")).toBeVisible();
  await expect(page.getByText("CHALLENGE")).toBeVisible();
  await expect(page.getByText("AVOID")).toBeVisible();
  await expect(page.getByText("Lee Sin")).toBeVisible();

  // Switching language updates <html lang>.
  await page.getByRole("button", { name: "Español" }).click();
  await expect(page.locator("html")).toHaveAttribute("lang", "es");
  const navEs = page.getByRole("navigation", { name: "Navegación principal" });
  await expect(navEs.getByRole("link", { name: "Campeones" })).toHaveAttribute("aria-current", "page");
  await page.getByRole("button", { name: "English" }).click();

  await page.getByRole("button", { name: "Log out" }).click();
  await expect(page).toHaveURL(/\/login$/);
});
