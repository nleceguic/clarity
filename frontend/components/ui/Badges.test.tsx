import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { Badge } from "./Badge";
import { ConfidenceBadge } from "./ConfidenceBadge";
import { QualityBadge } from "./QualityBadge";
import { ResultBadge } from "./ResultBadge";
import { renderWithLocale } from "./test-utils";

describe("Badge", () => {
  it("uses tone classes, or the solid fill when given one", () => {
    renderWithLocale(
      <>
        <Badge tone="warning">Toned</Badge>
        <Badge solid={{ background: "var(--ds-win)", color: "var(--ds-on-win)" }}>Solid</Badge>
      </>,
    );
    expect(screen.getByText("Toned")).toHaveClass("text-warning");
    expect(screen.getByText("Solid")).toHaveStyle({ backgroundColor: "var(--ds-win)", color: "var(--ds-on-win)" });
  });
});

describe("ConfidenceBadge", () => {
  it.each([
    ["high", "High confidence", 3],
    ["medium", "Medium confidence", 2],
    ["low", "Low confidence", 1],
  ] as const)("labels %s confidence in text, with %s filled dots hidden from assistive tech", (level, label, filled) => {
    const { container } = renderWithLocale(<ConfidenceBadge level={level} />);
    expect(screen.getByText(label)).toBeInTheDocument();
    const dots = container.querySelectorAll('[aria-hidden="true"] > span');
    expect(dots).toHaveLength(3);
    const filledDots = Array.from(dots).filter((dot) => (dot as HTMLElement).style.backgroundColor !== "transparent");
    expect(filledDots).toHaveLength(filled);
  });

  it("derives the level from a numeric value and shows it as a percentage", () => {
    renderWithLocale(
      <>
        <ConfidenceBadge value={0.584} />
        <ConfidenceBadge value={0.65} />
        <ConfidenceBadge value={0.7} />
      </>,
    );
    expect(screen.getByText("Low confidence")).toHaveTextContent("58%");
    expect(screen.getByText("Medium confidence")).toHaveTextContent("65%");
    expect(screen.getByText("High confidence")).toHaveTextContent("70%");
  });
});

describe("QualityBadge", () => {
  it("always renders the quality level together with its confidence", () => {
    renderWithLocale(<QualityBadge level="Questionable" confidence={{ value: 0.3 }} />);
    expect(screen.getByText("Questionable")).toHaveStyle({ backgroundColor: "var(--ds-quality-questionable)" });
    expect(screen.getByText("Low confidence")).toBeInTheDocument();
  });

  it.each(["Excellent", "Good", "Neutral", "Questionable", "Bad", "Critical"] as const)("maps %s to its fixed quality token", (level) => {
    renderWithLocale(<QualityBadge level={level} confidence={{ level: "high" }} />);
    expect(screen.getByText(level)).toHaveStyle({
      backgroundColor: `var(--ds-quality-${level.toLowerCase()})`,
      color: `var(--ds-on-quality-${level.toLowerCase()})`,
    });
  });
});

describe("ResultBadge", () => {
  it("uses the result tokens, not the quality or severity ones", () => {
    renderWithLocale(
      <>
        <ResultBadge win />
        <ResultBadge win={false} />
      </>,
    );
    expect(screen.getByText("Victory")).toHaveStyle({ backgroundColor: "var(--ds-win)" });
    expect(screen.getByText("Defeat")).toHaveStyle({ backgroundColor: "var(--ds-loss)" });
  });
});
