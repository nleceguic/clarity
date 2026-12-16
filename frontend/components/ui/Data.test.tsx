import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ConfidenceBadge } from "./ConfidenceBadge";
import { ProgressBar } from "./ProgressBar";
import { StatTile } from "./StatTile";
import { renderWithLocale } from "./test-utils";

describe("ProgressBar", () => {
  it("exposes its value through progressbar ARIA attributes", () => {
    renderWithLocale(<ProgressBar label="Goal progress" value={0.642} />);
    const bar = screen.getByRole("progressbar", { name: "Goal progress" });
    expect(bar).toHaveAttribute("aria-valuenow", "64");
    expect(bar).toHaveAttribute("aria-valuemin", "0");
    expect(bar).toHaveAttribute("aria-valuemax", "100");
    expect(screen.getByText("64%")).toHaveClass("tabular-nums");
  });

  it("clamps out-of-range values", () => {
    renderWithLocale(<ProgressBar label="Over" value={1.4} />);
    expect(screen.getByRole("progressbar")).toHaveAttribute("aria-valuenow", "100");
  });

  it("keeps an unknown value unknown instead of showing zero", () => {
    renderWithLocale(<ProgressBar label="Objective control" value={null} />);
    const bar = screen.getByRole("progressbar");
    expect(bar).not.toHaveAttribute("aria-valuenow");
    expect(bar).toHaveAttribute("aria-valuetext", "Unknown");
    expect(bar.children).toHaveLength(0);
  });
});

describe("StatTile", () => {
  it("renders the value with tabular numerals and its confidence", () => {
    renderWithLocale(<StatTile label="Decision quality" value="61" confidence={<ConfidenceBadge level="medium" />} />);
    expect(screen.getByText("61")).toHaveClass("tabular-nums");
    expect(screen.getByText("Medium confidence")).toBeInTheDocument();
  });

  it("renders an explicit unavailable state for a null value", () => {
    renderWithLocale(<StatTile label="Most improved" value={null} />);
    expect(screen.getByText("Not available")).toBeInTheDocument();
  });
});
