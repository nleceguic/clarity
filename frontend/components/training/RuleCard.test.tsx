import { render, screen, fireEvent } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { RuleCard } from "./RuleCard";
import type { PatternResponse } from "@/lib/api-client";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

const pattern: PatternResponse = {
  id: "p1",
  taxonomyCode: "VisionError",
  occurrences: 11,
  gamesAffected: 9,
  gamesSampled: 20,
  trend: "Stable",
  impact: 0.6,
  confidence: 0.7,
  rootCause: null,
  preventionRule: {
    id: "r1",
    description:
      "Your recurring vision error pattern (11x across 20 games):\n\n" +
      "This may indicate a habit of not checking vision before committing.\n\n" +
      "The frequency suggests a consolidated habit.\n\n" +
      "Goal: check for vision before every gank.",
    isActive: true,
    createdAtUtc: "2026-08-01T00:00:00Z",
  },
};

describe("RuleCard", () => {
  it("renders the taxonomy label, frequency chip, body paragraphs, and a separate Objetivo/Goal callout", () => {
    render(
      <LocaleProvider>
        <RuleCard pattern={pattern} pending={false} onAccept={() => {}} />
      </LocaleProvider>,
    );

    expect(screen.getByText("Vision error")).toBeInTheDocument();
    expect(screen.getByText("11/20 games")).toBeInTheDocument();
    expect(screen.getByText(/This may indicate a habit/)).toBeInTheDocument();
    expect(screen.getByText(/The frequency suggests/)).toBeInTheDocument();
    // The redundant intro paragraph is dropped from the body, not rendered
    expect(screen.queryByText(/Your recurring vision error pattern/)).not.toBeInTheDocument();
    // The Goal line is shown in its own callout with the "Goal:" prefix stripped
    expect(screen.getByText("check for vision before every gank.")).toBeInTheDocument();
    expect(screen.queryByText(/^Goal: check/)).not.toBeInTheDocument();
  });

  it("calls onAccept with the prevention rule id when the accept button is clicked", () => {
    const onAccept = vi.fn();
    render(
      <LocaleProvider>
        <RuleCard pattern={pattern} pending={false} onAccept={onAccept} />
      </LocaleProvider>,
    );

    fireEvent.click(screen.getByRole("button"));

    expect(onAccept).toHaveBeenCalledWith("r1");
  });

  it("disables the accept button while pending", () => {
    render(
      <LocaleProvider>
        <RuleCard pattern={pattern} pending={true} onAccept={() => {}} />
      </LocaleProvider>,
    );

    expect(screen.getByRole("button")).toBeDisabled();
  });

  it("renders nothing when the pattern has no prevention rule", () => {
    const { container } = render(
      <LocaleProvider>
        <RuleCard pattern={{ ...pattern, preventionRule: null }} pending={false} onAccept={() => {}} />
      </LocaleProvider>,
    );

    expect(container).toBeEmptyDOMElement();
  });
});
