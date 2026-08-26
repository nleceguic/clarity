import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { StatCard } from "./StatCard";

describe("StatCard", () => {
  it("renders a label and value when available", () => {
    render(<StatCard label="Winrate" value="54%" />);
    expect(screen.getByText("Winrate")).toBeInTheDocument();
    expect(screen.getByText("54%")).toBeInTheDocument();
  });

  it("renders an explicit unavailable state instead of a blank value", () => {
    render(<StatCard label="Decision quality" value={null} unavailableReason="not yet available from the API" />);
    expect(screen.getByText("Decision quality")).toBeInTheDocument();
    expect(screen.getByText(/not yet available from the API/)).toBeInTheDocument();
  });
});
