import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ReplayButton } from "./ReplayButton";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

describe("ReplayButton", () => {
  it("renders nothing when no local replay signal is available", () => {
    render(
      <LocaleProvider>
        <ReplayButton matchId="m1" />
      </LocaleProvider>,
    );
    expect(screen.queryByRole("button", { name: /View in Replay/ })).not.toBeInTheDocument();
  });
});
