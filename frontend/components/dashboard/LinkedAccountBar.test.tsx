import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { api, type AccountSummaryResponse, type AnalysisRunResponse } from "@/lib/api-client";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";
import { LinkedAccountBar } from "./LinkedAccountBar";

vi.mock("@/lib/api-client", async (importOriginal) => {
  const original = await importOriginal<typeof import("@/lib/api-client")>();
  return { ...original, api: { ...original.api, ingestAccount: vi.fn() } };
});

const account = {
  accountId: "account-1",
  riotGameName: "Faded Sky",
  riotTagLine: "EUW",
  currentRank: null,
} as AccountSummaryResponse;

function renderBar(syncInProgress: boolean, onSyncStarted = vi.fn()) {
  render(
    <LocaleProvider>
      <LinkedAccountBar account={account} syncInProgress={syncInProgress} onSyncStarted={onSyncStarted} />
    </LocaleProvider>,
  );
  return onSyncStarted;
}

describe("LinkedAccountBar", () => {
  afterEach(() => vi.mocked(api.ingestAccount).mockReset());

  it("hands the started run's id to the page", async () => {
    vi.mocked(api.ingestAccount).mockResolvedValue({ runId: "run-7" } as AnalysisRunResponse);
    const onSyncStarted = renderBar(false);

    fireEvent.click(screen.getByRole("button", { name: "Sync now" }));

    await waitFor(() => expect(onSyncStarted).toHaveBeenCalledWith("run-7"));
    expect(api.ingestAccount).toHaveBeenCalledWith("account-1");
  });

  it("keeps the button disabled while a sync is running", () => {
    renderBar(true);
    expect(screen.getByRole("button", { name: "Syncing…" })).toBeDisabled();
  });
});
