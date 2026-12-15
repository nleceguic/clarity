import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { api, type AnalysisRunResponse, type LinkAccountResponse } from "@/lib/api-client";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";
import { AccountLinkForm } from "./AccountLinkForm";

vi.mock("@/lib/api-client", async (importOriginal) => {
  const original = await importOriginal<typeof import("@/lib/api-client")>();
  return { ...original, api: { ...original.api, linkAccount: vi.fn(), ingestAccount: vi.fn() } };
});

function linked(analysisRunId: string | null): LinkAccountResponse {
  return { accountId: "account-1", puuid: "puuid", summonerLevel: 100, currentRank: null, analysisRunId };
}

function submit() {
  const onLinked = vi.fn();
  render(
    <LocaleProvider>
      <AccountLinkForm onLinked={onLinked} />
    </LocaleProvider>,
  );
  fireEvent.change(screen.getByPlaceholderText("Game name"), { target: { value: "Faded Sky" } });
  fireEvent.change(screen.getByPlaceholderText("Tag"), { target: { value: "EUW" } });
  fireEvent.click(screen.getByRole("button", { name: "Link account" }));
  return onLinked;
}

describe("AccountLinkForm", () => {
  afterEach(() => {
    vi.mocked(api.linkAccount).mockReset();
    vi.mocked(api.ingestAccount).mockReset();
  });

  it("follows the sync linking started instead of starting a second one", async () => {
    vi.mocked(api.linkAccount).mockResolvedValue(linked("run-1"));

    const onLinked = submit();

    await waitFor(() => expect(onLinked).toHaveBeenCalledWith("run-1"));
    expect(api.ingestAccount).not.toHaveBeenCalled();
  });

  it("starts a sync itself when linking could not queue one", async () => {
    vi.mocked(api.linkAccount).mockResolvedValue(linked(null));
    vi.mocked(api.ingestAccount).mockResolvedValue({ runId: "run-2" } as AnalysisRunResponse);

    const onLinked = submit();

    await waitFor(() => expect(onLinked).toHaveBeenCalledWith("run-2"));
  });

  it("still reports the link when that fallback sync cannot start", async () => {
    vi.mocked(api.linkAccount).mockResolvedValue(linked(null));
    vi.mocked(api.ingestAccount).mockRejectedValue(new Error("down"));

    const onLinked = submit();

    await waitFor(() => expect(onLinked).toHaveBeenCalledWith(null));
  });
});
