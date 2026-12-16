import { fireEvent, screen } from "@testing-library/react";
import { SWRConfig } from "swr";
import { afterEach, describe, expect, it, vi } from "vitest";
import { api, type MatchSummaryResponse } from "@/lib/api-client";
import { renderWithLocale } from "@/components/ui/test-utils";
import MatchesPage from "./page";

const match: MatchSummaryResponse = {
  matchId: "m1",
  riotMatchId: "EUW1_1",
  gameStartUtc: "2026-08-25T00:00:00Z",
  durationSeconds: 1800,
  queueId: 420,
  championId: 64,
  championName: "Lee Sin",
  role: "Jungle",
  win: true,
  decisionCount: 0,
  qualityDistribution: [],
  qualityConfidence: null,
};

function renderPage() {
  return renderWithLocale(
    <SWRConfig value={{ provider: () => new Map(), shouldRetryOnError: false, dedupingInterval: 0 }}>
      <MatchesPage />
    </SWRConfig>,
  );
}

describe("MatchesPage", () => {
  afterEach(() => vi.restoreAllMocks());

  it("shows skeletons while loading, then one card per match", async () => {
    let resolve!: (matches: MatchSummaryResponse[]) => void;
    vi.spyOn(api, "getMatches").mockReturnValue(new Promise((r) => (resolve = r)));
    renderPage();

    expect(screen.getAllByRole("status", { name: "Loading" }).length).toBeGreaterThan(0);

    resolve([match, { ...match, matchId: "m2" }]);
    expect(await screen.findAllByRole("link", { name: /Lee Sin/ })).toHaveLength(2);
    expect(screen.queryByRole("status")).not.toBeInTheDocument();
  });

  it("links to account linking when there are no matches", async () => {
    vi.spyOn(api, "getMatches").mockResolvedValue([]);
    renderPage();

    expect(await screen.findByText("No matches analyzed yet")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Link your account" })).toHaveAttribute("href", "/");
  });

  it("reports a failed load and recovers on retry", async () => {
    vi.spyOn(api, "getMatches").mockRejectedValueOnce(new Error("boom")).mockResolvedValue([match]);
    renderPage();

    expect(await screen.findByRole("alert")).toHaveTextContent("Could not load your matches");
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));

    expect(await screen.findByRole("link", { name: /Lee Sin/ })).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });
});
