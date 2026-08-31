"use client";

import type { TrainingGoalResponse } from "@/lib/api-client";
import { TaxonomyIcon } from "@/components/training/TaxonomyIcon";
import { parseRuleDescription } from "@/lib/training/parseRuleDescription";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { TAXONOMY_LABELS, TREND_LABELS, localize } from "@/lib/i18n/translations";

interface TrainingGoalCardProps {
  goal: TrainingGoalResponse | null;
}

export function TrainingGoalCard({ goal }: TrainingGoalCardProps) {
  const { locale, t } = useLocale();

  if (!goal) {
    return (
      <div className="rounded-lg border border-dashed border-primary-blue/30 bg-surface p-4 text-sm text-primary-blue/60">
        {t("training.noActiveGoal")}
      </div>
    );
  }

  // goal.description already contains the "Goal:"/"Objetivo:" line, extracted below into its own
  // callout — targetMetricDescription is that same line in isolation, kept in the API response for
  // goal-progress use elsewhere, not re-rendered separately here to avoid showing it twice.
  const { bodyParagraphs, goalLine } = parseRuleDescription(goal.description, true);
  const taxonomyCode = goal.currentPatternSnapshot?.taxonomyCode;

  return (
    <div className="space-y-3 rounded-lg border border-primary-blue/10 bg-surface p-4">
      {taxonomyCode && (
        <div className="flex items-center gap-2">
          <TaxonomyIcon taxonomyCode={taxonomyCode} />
          <span className="font-medium text-navy">{localize(TAXONOMY_LABELS, locale, taxonomyCode)}</span>
        </div>
      )}

      <div className="text-navy">
        {bodyParagraphs.map((paragraph, index) => (
          <p key={index} className={index > 0 ? "mt-2" : undefined}>
            {paragraph}
          </p>
        ))}
      </div>

      {goalLine && (
        <div className="rounded-md border border-accent-blue/20 bg-accent-blue/5 p-3">
          <div className="text-xs font-semibold uppercase tracking-wide text-accent-blue">{t("training.goalLabel")}</div>
          <p className="mt-1 text-sm text-navy">{goalLine}</p>
        </div>
      )}

      {goal.currentPatternSnapshot && (
        <p className="text-xs text-primary-blue/60">
          {t("training.currentTrend", {
            trend: localize(TREND_LABELS, locale, goal.currentPatternSnapshot.trend),
            occurrences: goal.currentPatternSnapshot.occurrences,
          })}
        </p>
      )}
    </div>
  );
}
