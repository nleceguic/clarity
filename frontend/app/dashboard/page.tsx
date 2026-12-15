"use client";

import { useCallback, useState } from "react";
import useSWR, { mutate } from "swr";
import { api } from "@/lib/api-client";
import { StatCard } from "@/components/dashboard/StatCard";
import { InsufficientDataNotice } from "@/components/dashboard/InsufficientDataNotice";
import { AccountLinkForm } from "@/components/dashboard/AccountLinkForm";
import { LinkedAccountBar } from "@/components/dashboard/LinkedAccountBar";
import { AnalysisRunProgress } from "@/components/dashboard/AnalysisRunProgress";
import { isAnalysisRunActive, useAnalysisRun } from "@/components/dashboard/useAnalysisRun";
import { MatchCard } from "@/components/dashboard/MatchCard";
import { TaxonomyIcon } from "@/components/training/TaxonomyIcon";
import { formatPercent } from "@/lib/format";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { TAXONOMY_LABELS, TREND_LABELS, localize } from "@/lib/i18n/translations";

function refreshDashboardData() {
  return Promise.all(
    ["accounts", "player-profile", "patterns", "strengths", "training-current", "matches"].map((key) => mutate(key)),
  );
}

export default function DashboardPage() {
  const { locale, t } = useLocale();
  const accounts = useSWR("accounts", api.getAccounts);
  const profile = useSWR("player-profile", api.getPlayerProfile);
  const patterns = useSWR("patterns", api.getPatterns);
  const strengths = useSWR("strengths", api.getStrengths);
  const training = useSWR("training-current", api.getTrainingCurrent);
  const matches = useSWR("matches", api.getMatches);

  const [activeRunId, setActiveRunId] = useState<string | null>(null);
  const run = useAnalysisRun(activeRunId, refreshDashboardData);
  const handleRunStarted = useCallback((runId: string | null) => {
    setActiveRunId(runId);
    // The account list changes on link; the rest refreshes again when the run ends.
    void refreshDashboardData();
  }, []);

  if (accounts.error || profile.error || patterns.error || strengths.error || training.error || matches.error) {
    return <p className="text-severity-high">{t("dashboard.loadError")}</p>;
  }

  if (!accounts.data || !profile.data || !patterns.data || !strengths.data || !training.data || !matches.data) {
    return <p className="text-primary-blue/60">{t("dashboard.loading")}</p>;
  }

  const topPattern = patterns.data.isAvailable ? patterns.data.patterns?.[0] : undefined;
  const topStrength = strengths.data.isAvailable ? strengths.data.strengths?.[0] : undefined;
  const currentFocus = training.data[0];
  const hasNoPatterns = patterns.data.isAvailable && (patterns.data.patterns?.length ?? 0) === 0;

  return (
    <div className="space-y-6">
      <h1 className="text-xl font-semibold text-navy">{t("dashboard.title")}</h1>

      {accounts.data.length === 0 ? (
        <AccountLinkForm onLinked={handleRunStarted} />
      ) : (
        <LinkedAccountBar
          account={accounts.data[0]}
          syncInProgress={activeRunId !== null && run.error === undefined && isAnalysisRunActive(run.data)}
          onSyncStarted={handleRunStarted}
        />
      )}
      {activeRunId && <AnalysisRunProgress run={run.data} pollFailed={run.error !== undefined} />}

      <div className="grid grid-cols-2 gap-4 sm:grid-cols-3">
        <StatCard
          label={t("dashboard.winrate")}
          value={profile.data.isAvailable && profile.data.winRate !== null ? formatPercent(profile.data.winRate) : null}
          unavailableReason={profile.data.unavailableReason ?? undefined}
        />
        <StatCard
          label={t("dashboard.topStrength")}
          value={topStrength?.category ?? null}
          unavailableReason={t("dashboard.topStrengthUnavailable")}
        />
        <StatCard
          label={t("dashboard.topWeakness")}
          value={topPattern ? localize(TAXONOMY_LABELS, locale, topPattern.taxonomyCode) : null}
          unavailableReason={t("dashboard.topWeaknessUnavailable")}
          icon={topPattern ? <TaxonomyIcon taxonomyCode={topPattern.taxonomyCode} /> : undefined}
        />
        <StatCard
          label={t("dashboard.currentFocus")}
          value={currentFocus?.targetMetricDescription ?? null}
          unavailableReason={t("dashboard.currentFocusUnavailable")}
          icon={
            currentFocus?.currentPatternSnapshot?.taxonomyCode ? (
              <TaxonomyIcon taxonomyCode={currentFocus.currentPatternSnapshot.taxonomyCode} />
            ) : undefined
          }
        />
        <StatCard
          label={t("dashboard.mostImproved")}
          value={
            currentFocus?.currentPatternSnapshot?.trend === "Decreasing" ? currentFocus.targetMetricDescription : null
          }
          unavailableReason={t("dashboard.mostImprovedUnavailable")}
          icon={
            currentFocus?.currentPatternSnapshot?.trend === "Decreasing" && currentFocus.currentPatternSnapshot.taxonomyCode ? (
              <TaxonomyIcon taxonomyCode={currentFocus.currentPatternSnapshot.taxonomyCode} />
            ) : undefined
          }
        />
      </div>

      {!patterns.data.isAvailable && (
        <InsufficientDataNotice
          what={t("insufficientData.patterns")}
          gamesSampled={patterns.data.gamesSampled ?? 0}
          minimumRequired={patterns.data.minimumRequired ?? 10}
        />
      )}
      {!strengths.data.isAvailable && (
        <InsufficientDataNotice
          what={t("insufficientData.strengths")}
          gamesSampled={strengths.data.gamesSampled ?? 0}
          minimumRequired={strengths.data.minimumRequired ?? 10}
        />
      )}
      {hasNoPatterns && <p className="text-sm text-primary-blue/60">{t("dashboard.noPatterns")}</p>}
      {topPattern && (
        <section className="space-y-2">
          <h2 className="text-sm font-medium text-primary-blue">{t("dashboard.recurringPattern")}</h2>
          <div className="space-y-2 rounded-lg border border-primary-blue/10 bg-surface p-4">
            <div className="flex items-center justify-between">
              <div className="flex items-center gap-2">
                <TaxonomyIcon taxonomyCode={topPattern.taxonomyCode} />
                <span className="font-medium text-navy">{localize(TAXONOMY_LABELS, locale, topPattern.taxonomyCode)}</span>
              </div>
              <span className="rounded-full bg-surface-muted px-2 py-0.5 text-xs text-primary-blue/70">
                {t("training.frequencyChip", { occurrences: topPattern.occurrences, gamesSampled: topPattern.gamesSampled })}
              </span>
            </div>
            <p className="text-sm text-navy">
              {t("dashboard.recurringPatternBody", {
                gamesAffected: topPattern.gamesAffected,
                gamesSampled: topPattern.gamesSampled,
                trend: localize(TREND_LABELS, locale, topPattern.trend),
              })}
            </p>
          </div>
        </section>
      )}

      <section className="space-y-2">
        <h2 className="text-sm font-medium text-primary-blue">{t("dashboard.recentMatches")}</h2>
        {matches.data.length === 0 ? (
          <p className="text-sm text-primary-blue/60">{t("dashboard.noMatches")}</p>
        ) : (
          <div className="space-y-2">
            {matches.data.map((m) => (
              <MatchCard key={m.matchId} match={m} />
            ))}
          </div>
        )}
      </section>
    </div>
  );
}
