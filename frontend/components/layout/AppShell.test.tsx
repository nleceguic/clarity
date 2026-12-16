import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import type { ReactElement } from "react";
import { SWRConfig } from "swr";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { usePathname } from "next/navigation";
import { api, type AccountSummaryResponse } from "@/lib/api-client";
import * as auth from "@/lib/auth";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";
import { renderWithLocale } from "@/components/ui/test-utils";
import { AppShell } from "./AppShell";
import { UserMenu } from "./UserMenu";

vi.mock("next/navigation", () => ({ usePathname: vi.fn() }));

const account: AccountSummaryResponse = {
  accountId: "a1",
  riotGameName: "Jungler",
  riotTagLine: "EUW",
  region: "euw1",
  summonerLevel: 100,
  currentRank: null,
};

function freshCache(ui: ReactElement) {
  return <SWRConfig value={{ provider: () => new Map(), shouldRetryOnError: false }}>{ui}</SWRConfig>;
}

beforeEach(() => {
  vi.mocked(usePathname).mockReturnValue("/matches");
  window.localStorage.clear();
  window.localStorage.setItem("clarity.displayName", "Test Player");
  vi.spyOn(api, "getAccounts").mockResolvedValue([account]);
});
afterEach(() => {
  vi.restoreAllMocks();
  window.localStorage.clear();
});

describe("UserMenu", () => {
  it("shows the display name and the linked Riot ID", async () => {
    renderWithLocale(freshCache(<UserMenu />));
    expect(screen.getByText("Test Player")).toBeInTheDocument();
    expect(await screen.findByText("Jungler#EUW")).toBeInTheDocument();
  });

  it("links to account linking when no Riot account is linked", async () => {
    vi.mocked(api.getAccounts).mockResolvedValue([]);
    renderWithLocale(freshCache(<UserMenu />));
    expect(await screen.findByRole("link", { name: "Link your Riot account" })).toHaveAttribute("href", "/");
  });

  it("ends the session on log out", async () => {
    const logout = vi.spyOn(auth, "logout").mockResolvedValue();
    renderWithLocale(freshCache(<UserMenu />));
    fireEvent.click(screen.getByRole("button", { name: "Log out" }));
    await waitFor(() => expect(logout).toHaveBeenCalledTimes(1));
  });
});

describe("AppShell mobile account panel", () => {
  // jsdom applies no CSS, so the desktop sidebar is in the document too: scope to the mobile header.
  const header = () => within(screen.getByRole("banner"));
  const toggle = () => header().getByRole("button", { name: "Account" });

  it("opens on tap and closes with Escape", () => {
    renderWithLocale(freshCache(<AppShell>content</AppShell>));
    expect(toggle()).toHaveAttribute("aria-expanded", "false");
    expect(header().queryByRole("button", { name: "Log out" })).not.toBeInTheDocument();

    fireEvent.click(toggle());
    expect(toggle()).toHaveAttribute("aria-expanded", "true");
    expect(header().getByRole("button", { name: "Log out" })).toBeInTheDocument();

    fireEvent.keyDown(window, { key: "Escape" });
    expect(toggle()).toHaveAttribute("aria-expanded", "false");
  });

  it("closes when the route changes", () => {
    const { rerender } = render(<LocaleProvider>{freshCache(<AppShell>content</AppShell>)}</LocaleProvider>);
    fireEvent.click(toggle());

    vi.mocked(usePathname).mockReturnValue("/patterns");
    rerender(<LocaleProvider>{freshCache(<AppShell>content</AppShell>)}</LocaleProvider>);
    expect(toggle()).toHaveAttribute("aria-expanded", "false");
  });
});
