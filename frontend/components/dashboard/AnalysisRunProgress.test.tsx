import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { AnalysisRunProgress } from "./AnalysisRunProgress";
import type { AnalysisRunResponse } from "@/lib/api-client";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

function run(overrides: Partial<AnalysisRunResponse>): AnalysisRunResponse {
  return {
    runId: "run-1",
    accountId: "account-1",
    kind: "Sync",
    status: "Queued",
    currentStep: null,
    matchesTotal: null,
    matchesFetched: 0,
    matchesSkipped: 0,
    matchesToAnalyze: null,
    matchesAnalyzed: 0,
    matchesFailed: 0,
    failures: [],
    errorCode: null,
    errorSummary: null,
    createdAtUtc: "2026-12-15T10:00:00Z",
    startedAtUtc: null,
    updatedAtUtc: "2026-12-15T10:00:00Z",
    completedAtUtc: null,
    ...overrides,
  };
}

function renderProgress(value: AnalysisRunResponse | undefined, pollFailed = false) {
  return render(
    <LocaleProvider>
      <AnalysisRunProgress run={value} pollFailed={pollFailed} />
    </LocaleProvider>,
  );
}

describe("AnalysisRunProgress", () => {
  it("shows the queued state before the first poll answers", () => {
    renderProgress(undefined);
    expect(screen.getByText("Waiting for the sync to start…")).toBeInTheDocument();
  });

  it("counts fetched, skipped and failed matches against the total while downloading", () => {
    renderProgress(
      run({
        status: "Fetching",
        currentStep: "FetchingMatches",
        matchesTotal: 20,
        matchesFetched: 6,
        matchesSkipped: 2,
        matchesFailed: 1,
        failures: [{ stage: "FetchMatch", riotMatchId: "EUW1_1" }],
      }),
    );
    expect(screen.getByText("Downloading matches: 9 of 20")).toBeInTheDocument();
    expect(screen.getByRole("progressbar")).toHaveAttribute("aria-valuenow", "9");
  });

  it("shows analysis progress once the number of matches to analyze is known", () => {
    renderProgress(run({ status: "Analyzing", currentStep: "AnalyzingMatches", matchesToAnalyze: 12, matchesAnalyzed: 5 }));
    expect(screen.getByText("Analyzing matches: 5 of 12")).toBeInTheDocument();
  });

  it("does not show a count before the number of matches to analyze is known", () => {
    renderProgress(run({ status: "Analyzing", currentStep: "AnalyzingMatches" }));
    expect(screen.getByText("Preparing the analysis…")).toBeInTheDocument();
    expect(screen.queryByRole("progressbar")).not.toBeInTheDocument();
  });

  it("names the player-level steps", () => {
    renderProgress(run({ status: "Analyzing", currentStep: "ComputingPatterns" }));
    expect(screen.getByText("Looking for recurring patterns…")).toBeInTheDocument();
  });

  it("reports how many matches a completed run analyzed", () => {
    renderProgress(run({ status: "Completed", matchesAnalyzed: 7 }));
    expect(screen.getByRole("status")).toHaveTextContent("Sync complete: 7 new matches analyzed.");
  });

  it("shows the API's error summary for a partially completed run", () => {
    renderProgress(run({ status: "PartiallyCompleted", matchesFailed: 2, errorSummary: "2 match(es) couldn't be processed." }));
    expect(screen.getByRole("status")).toHaveTextContent("2 match(es) couldn't be processed.");
  });

  it("shows the API's error summary as an alert for a failed run", () => {
    renderProgress(
      run({ status: "Failed", errorCode: "RiotApiKeyRejected", errorSummary: "Riot rejected Clarity's API key." }),
    );
    expect(screen.getByRole("alert")).toHaveTextContent("Riot rejected Clarity's API key.");
  });

  it("says so when the progress cannot be read", () => {
    renderProgress(undefined, true);
    expect(screen.getByText("Could not check the sync's progress. Retrying…")).toBeInTheDocument();
  });
});
