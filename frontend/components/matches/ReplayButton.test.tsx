import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ReplayButton } from "./ReplayButton";

describe("ReplayButton", () => {
  it("renders nothing when no local replay signal is available", () => {
    render(<ReplayButton matchId="m1" />);
    expect(screen.queryByRole("button", { name: /View in Replay/ })).not.toBeInTheDocument();
  });
});
