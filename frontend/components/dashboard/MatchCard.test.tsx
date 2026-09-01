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
