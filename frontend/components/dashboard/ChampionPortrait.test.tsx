import { render, screen, fireEvent } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ChampionPortrait } from "./ChampionPortrait";

describe("ChampionPortrait", () => {
  it("renders an img with the Data Dragon URL for a known championId", () => {
    render(<ChampionPortrait championId={64} championName="Lee Sin" />);
    const img = screen.getByRole("img", { name: "Lee Sin" });
    expect(img).toHaveAttribute("src", expect.stringContaining("LeeSin.png"));
  });

  it("renders a lettered fallback for an unmapped championId", () => {
    render(<ChampionPortrait championId={999999} championName="Some New Champ" />);
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
    expect(screen.getByText("SO")).toBeInTheDocument();
  });

  it("falls back to the lettered avatar when the real image fails to load", () => {
    render(<ChampionPortrait championId={64} championName="Lee Sin" />);
    const img = screen.getByRole("img", { name: "Lee Sin" });
    fireEvent.error(img);
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
    expect(screen.getByText("LE")).toBeInTheDocument();
  });
});
