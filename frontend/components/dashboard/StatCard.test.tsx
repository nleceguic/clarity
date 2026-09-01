import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { StatCard } from "./StatCard";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

describe("StatCard", () => {
  it("renders a label and value when available", () => {
    render(
      <LocaleProvider>
        <StatCard label="Winrate" value="54%" />
      </LocaleProvider>,
    );
    expect(screen.getByText("Winrate")).toBeInTheDocument();
    expect(screen.getByText("54%")).toBeInTheDocument();
  });

  it("renders an explicit unavailable state instead of a blank value", () => {
    render(
      <LocaleProvider>
        <StatCard label="Decision quality" value={null} unavailableReason="not yet available from the API" />
      </LocaleProvider>,
    );
    expect(screen.getByText("Decision quality")).toBeInTheDocument();
    expect(screen.getByText(/not yet available from the API/)).toBeInTheDocument();
  });

  it("renders an optional icon next to the label", () => {
    render(
      <LocaleProvider>
        <StatCard label="Top weakness" value="Vision error" icon={<span data-testid="stat-icon">icon</span>} />
      </LocaleProvider>,
    );
    expect(screen.getByTestId("stat-icon")).toBeInTheDocument();
  });
});
