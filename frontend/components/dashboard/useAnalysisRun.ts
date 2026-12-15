"use client";

import { useEffect, useRef } from "react";
import useSWR from "swr";
import { api, type AnalysisRunResponse } from "@/lib/api-client";

export const ANALYSIS_RUN_POLL_INTERVAL_MS = 1500;

export function isAnalysisRunActive(run: AnalysisRunResponse | undefined): boolean {
  return !run || run.status === "Queued" || run.status === "Fetching" || run.status === "Analyzing";
}

/**
 * Polls GET /analysis/{runId} until the run reaches Completed, PartiallyCompleted or Failed, then calls
 * `onFinished` once for that run. A null runId polls nothing.
 */
export function useAnalysisRun(runId: string | null, onFinished: () => void) {
  const swr = useSWR(runId ? ["analysis-run", runId] : null, ([, id]: [string, string]) => api.getAnalysisRun(id), {
    refreshInterval: (latest) => (isAnalysisRunActive(latest) ? ANALYSIS_RUN_POLL_INTERVAL_MS : 0),
    revalidateOnFocus: false,
  });

  const reportedRunId = useRef<string | null>(null);
  const run = swr.data;
  useEffect(() => {
    if (run && !isAnalysisRunActive(run) && reportedRunId.current !== run.runId) {
      reportedRunId.current = run.runId;
      onFinished();
    }
  }, [run, onFinished]);

  return swr;
}
