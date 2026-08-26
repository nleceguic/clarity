import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { TrainingGoalCard } from "./TrainingGoalCard";
import type { TrainingGoalResponse } from "@/lib/api-client";

const goal: TrainingGoalResponse = {
  id: "g1",
  description: "Check wave state before every gank.",
  targetMetricDescription: "Goal: reduce low-value ganks below 0.5/game.",
  isAchieved: false,
  createdAtUtc: "2026-08-01T00:00:00Z",
  achievedAtUtc: null,
  currentPatternSnapshot: { taxonomyCode: "GankError", trend: "Decreasing", impact: 0.4, occurrences: 6 },
};

describe("TrainingGoalCard", () => {
  it("renders the goal description, target metric, and current trend", () => {
    render(<TrainingGoalCard goal={goal} />);
    expect(screen.getByText(/Check wave state before every gank/)).toBeInTheDocument();
    expect(screen.getByText(/reduce low-value ganks below 0.5\/game/)).toBeInTheDocument();
    expect(screen.getByText(/Decreasing/)).toBeInTheDocument();
  });

  it("renders an explicit empty state when there is no active goal", () => {
    render(<TrainingGoalCard goal={null} />);
    expect(screen.getByText(/No active training goal/)).toBeInTheDocument();
  });
});
