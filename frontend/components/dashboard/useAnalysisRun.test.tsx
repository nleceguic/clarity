import { act, renderHook, waitFor } from "@testing-library/react";
import type { ReactNode } from "react";
import { SWRConfig } from "swr";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { api, type AnalysisRunResponse } from "@/lib/api-client";
import { ANALYSIS_RUN_POLL_INTERVAL_MS, useAnalysisRun } from "./useAnalysisRun";

vi.mock("@/lib/api-client", async (importOriginal) => {
  const original = await importOriginal<typeof import("@/lib/api-client")>();
  return { ...original, api: { ...original.api, getAnalysisRun: vi.fn() } };
});

function wrapper({ children }: { children: ReactNode }) {
  return <SWRConfig value={{ provider: () => new Map(), dedupingInterval: 0 }}>{children}</SWRConfig>;
}

function runWithStatus(status: AnalysisRunResponse["status"]): AnalysisRunResponse {
  return { runId: "run-1", status } as AnalysisRunResponse;
}

describe("useAnalysisRun", () => {
  beforeEach(() => vi.useFakeTimers({ shouldAdvanceTime: true }));
  afterEach(() => {
    vi.useRealTimers();
    vi.mocked(api.getAnalysisRun).mockReset();
  });

  it("polls until the run ends, then calls onFinished once and stops polling", async () => {
    vi.mocked(api.getAnalysisRun)
      .mockResolvedValueOnce(runWithStatus("Fetching"))
      .mockResolvedValueOnce(runWithStatus("Analyzing"))
      .mockResolvedValue(runWithStatus("Completed"));
    const onFinished = vi.fn();

    const { result } = renderHook(() => useAnalysisRun("run-1", onFinished), { wrapper });

    await waitFor(() => expect(result.current.data?.status).toBe("Fetching"));
    await act(() => vi.advanceTimersByTimeAsync(ANALYSIS_RUN_POLL_INTERVAL_MS));
    await waitFor(() => expect(result.current.data?.status).toBe("Analyzing"));
    await act(() => vi.advanceTimersByTimeAsync(ANALYSIS_RUN_POLL_INTERVAL_MS));
    await waitFor(() => expect(result.current.data?.status).toBe("Completed"));

    const callsAtEnd = vi.mocked(api.getAnalysisRun).mock.calls.length;
    await act(() => vi.advanceTimersByTimeAsync(ANALYSIS_RUN_POLL_INTERVAL_MS * 3));

    expect(onFinished).toHaveBeenCalledTimes(1);
    expect(vi.mocked(api.getAnalysisRun).mock.calls.length).toBe(callsAtEnd);
    expect(api.getAnalysisRun).toHaveBeenCalledWith("run-1");
  });

  it("does not poll without a run id", async () => {
    renderHook(() => useAnalysisRun(null, vi.fn()), { wrapper });
    await act(() => vi.advanceTimersByTimeAsync(ANALYSIS_RUN_POLL_INTERVAL_MS * 2));
    expect(api.getAnalysisRun).not.toHaveBeenCalled();
  });
});
