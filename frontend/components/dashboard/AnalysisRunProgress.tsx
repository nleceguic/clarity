"use client";

import type { AnalysisRunResponse } from "@/lib/api-client";
import { useLocale } from "@/lib/i18n/LocaleContext";
import type { TranslationKey } from "@/lib/i18n/translations";

interface AnalysisRunProgressProps {
  /** Undefined until the first poll answers. */
  run: AnalysisRunResponse | undefined;
  pollFailed: boolean;
}

const STEP_LABELS: Record<NonNullable<AnalysisRunResponse["currentStep"]>, TranslationKey> = {
  FetchingMatchList: "analysisRun.fetchingMatchList",
  FetchingMatches: "analysisRun.fetchingMatches",
  AnalyzingMatches: "analysisRun.analyzingMatches",
  ComputingProfile: "analysisRun.computingProfile",
  ComputingPatterns: "analysisRun.computingPatterns",
  ComputingChampionRecommendations: "analysisRun.computingChampionRecommendations",
};

/** The counting steps' label while their total is not known yet. */
const UNCOUNTED_STEP_LABELS: Partial<Record<NonNullable<AnalysisRunResponse["currentStep"]>, TranslationKey>> = {
  FetchingMatches: "analysisRun.fetchingMatchList",
  AnalyzingMatches: "analysisRun.preparingAnalysis",
};

function failuresAt(run: AnalysisRunResponse, stage: "FetchMatch" | "AnalyzeMatch") {
  return run.failures.filter((f) => f.stage === stage).length;
}

/** Matches done and expected for the counting steps; null while the total is unknown or for the other steps. */
function stepCounts(run: AnalysisRunResponse): { done: number; total: number } | null {
  if (run.currentStep === "FetchingMatches" && run.matchesTotal !== null) {
    return { done: run.matchesFetched + run.matchesSkipped + failuresAt(run, "FetchMatch"), total: run.matchesTotal };
  }
  if (run.currentStep === "AnalyzingMatches" && run.matchesToAnalyze !== null) {
    return { done: run.matchesAnalyzed + failuresAt(run, "AnalyzeMatch"), total: run.matchesToAnalyze };
  }
  return null;
}

export function AnalysisRunProgress({ run, pollFailed }: AnalysisRunProgressProps) {
  const { t } = useLocale();

  if (run?.status === "Completed") {
    return (
      <p role="status" className="text-sm text-severity-low">
        {run.matchesAnalyzed > 0
          ? t("analysisRun.completed", { analyzed: run.matchesAnalyzed })
          : t("analysisRun.completedNothingNew")}
      </p>
    );
  }

  if (run?.status === "PartiallyCompleted") {
    return (
      <p role="status" className="text-sm text-severity-medium">
        {run.errorSummary ?? t("analysisRun.completed", { analyzed: run.matchesAnalyzed })}
      </p>
    );
  }

  if (run?.status === "Failed") {
    return (
      <p role="alert" className="text-sm text-severity-high">
        {run.errorSummary ?? t("analysisRun.failed")}
      </p>
    );
  }

  const counts = run ? stepCounts(run) : null;
  const label = !run?.currentStep || run.status === "Queued"
    ? t("analysisRun.queued")
    : counts
      ? t(STEP_LABELS[run.currentStep], counts)
      : t(UNCOUNTED_STEP_LABELS[run.currentStep] ?? STEP_LABELS[run.currentStep]);

  return (
    <div role="status" className="space-y-1.5 rounded-lg border border-primary-blue/10 bg-surface p-3 text-sm">
      <p className="text-primary-blue/80">{label}</p>
      {counts && counts.total > 0 && (
        <div
          role="progressbar"
          aria-valuemin={0}
          aria-valuemax={counts.total}
          aria-valuenow={counts.done}
          className="h-1.5 w-full overflow-hidden rounded-full bg-surface-muted"
        >
          <div className="h-full bg-accent-blue" style={{ width: `${Math.round((counts.done / counts.total) * 100)}%` }} />
        </div>
      )}
      {pollFailed && <p className="text-severity-medium">{t("analysisRun.pollError")}</p>}
    </div>
  );
}
