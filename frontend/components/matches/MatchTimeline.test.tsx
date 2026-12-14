import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { MatchTimeline } from "./MatchTimeline";
import type { DecisionPointResponse, TimelineEventResponse } from "@/lib/api-client";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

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
  knowledgeSnapshot: { timestampMs: 600000, isAvailable: false, unavailableReason: "NoKnowledgeStatesPersisted", enemyJungler: null, enemySummonerSpells: [], observations: [] },
};

describe("MatchTimeline", () => {
  it("renders both raw game events and decision points on the same axis, in time order", () => {
    render(
      <LocaleProvider>
        <MatchTimeline events={[killEvent]} decisions={[gank]} durationSeconds={1200} onEventSelect={() => {}} />
      </LocaleProvider>,
    );
    const markers = screen.getAllByRole("button", { name: /./ });
    expect(markers[0]).toHaveTextContent("5:00");
    expect(markers[1]).toHaveTextContent("10:00");
  });

  it("calls onEventSelect with the decision id when a decision marker is clicked", () => {
    const onEventSelect = vi.fn();
    render(
      <LocaleProvider>
        <MatchTimeline events={[]} decisions={[gank]} durationSeconds={1200} onEventSelect={onEventSelect} />
      </LocaleProvider>,
    );
    fireEvent.click(screen.getByRole("button", { name: /Gank/ }));
    expect(onEventSelect).toHaveBeenCalledWith("d1");
  });
});
