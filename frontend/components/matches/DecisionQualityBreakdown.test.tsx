import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { DecisionQualityBreakdown } from "./DecisionQualityBreakdown";
import type { DecisionPointResponse } from "@/lib/api-client";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

function decision(qualityLevel: DecisionPointResponse["qualityLevel"]): DecisionPointResponse {
  return {
    id: qualityLevel,
    timestampMs: 0,
    type: "Gank",
    observableScore: 0.5,
    observableScoreConfidence: 0.8,
    trueStateScore: 0.5,
    trueStateScoreConfidence: 0.8,
    qualityLevel,
    qualityConfidence: 0.8,
    action: null,
    alternatives: [],
    errors: [],
    strengths: [],
    knowledgeSnapshot: { timestampMs: 0, isAvailable: false, unavailableReason: "NoKnowledgeStatesPersisted", enemyJungler: null, enemySummonerSpells: [], observations: [] },
  };
}

describe("DecisionQualityBreakdown", () => {
  it("counts decisions per quality level", () => {
    render(
      <LocaleProvider>
        <DecisionQualityBreakdown decisions={[decision("Good"), decision("Good"), decision("Bad")]} />
      </LocaleProvider>,
    );
    expect(screen.getByText("Good")).toBeInTheDocument();
    expect(screen.getByText("2")).toBeInTheDocument();
    expect(screen.getByText("Bad")).toBeInTheDocument();
    expect(screen.getByText("1")).toBeInTheDocument();
  });

  it("renders an explicit empty state with no decisions", () => {
    render(
      <LocaleProvider>
        <DecisionQualityBreakdown decisions={[]} />
      </LocaleProvider>,
    );
    expect(screen.getByText(/No decision points recorded/)).toBeInTheDocument();
  });
});
