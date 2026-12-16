import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { MatchCard } from "./MatchCard";
import type { MatchSummaryResponse } from "@/lib/api-client";
import { renderWithLocale } from "@/components/ui/test-utils";

const winMatch: MatchSummaryResponse = {
  matchId: "m1",
  riotMatchId: "EUW1_1",
  gameStartUtc: "2026-08-25T00:00:00Z",
  durationSeconds: 1830,
  queueId: 420,
  championId: 64,
  championName: "Lee Sin",
  role: "Jungle",
  win: true,
};

describe("MatchCard", () => {
  it("shows champion, result, date, duration and role, and links to the match report", () => {
    renderWithLocale(<MatchCard match={winMatch} />);

    expect(screen.getByText("Lee Sin")).toBeInTheDocument();
    expect(screen.getByText("Victory")).toBeInTheDocument();
    expect(screen.getByText("Aug 25, 2026")).toHaveAttribute("dateTime", "2026-08-25T00:00:00Z");
    expect(screen.getByText(/31 min · Jungle/)).toBeInTheDocument();
    expect(screen.getByRole("link")).toHaveAttribute("href", "/matches/m1");
  });

  it("shows a defeat for a loss", () => {
    renderWithLocale(<MatchCard match={{ ...winMatch, win: false }} />);
    expect(screen.getByText("Defeat")).toBeInTheDocument();
  });

  it("says the champion is unknown when the API sends an empty name", () => {
    renderWithLocale(<MatchCard match={{ ...winMatch, championName: "" }} />);
    expect(screen.getByText("Unknown")).toBeInTheDocument();
  });
});
