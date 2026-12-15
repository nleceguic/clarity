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
  currentPatternSnapshot: { taxonomyCode: "GankError", trend: "Decreasing", impact: 0.4, confidence: 0.7, occurrences: 6 },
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
