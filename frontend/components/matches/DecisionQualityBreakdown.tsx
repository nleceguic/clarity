"use client";

import type { DecisionPointResponse, DecisionQualityLevel } from "@/lib/api-client";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { QUALITY_LEVEL_LABELS, localize } from "@/lib/i18n/translations";

const LEVELS: DecisionQualityLevel[] = ["Excellent", "Good", "Neutral", "Questionable", "Bad", "Critical"];

interface DecisionQualityBreakdownProps {
  decisions: DecisionPointResponse[];
}

export function DecisionQualityBreakdown({ decisions }: DecisionQualityBreakdownProps) {
  const { locale, t } = useLocale();

  if (decisions.length === 0) {
    return <p className="text-sm text-primary-blue/60">{t("match.noDecisions")}</p>;
  }

  const counts = new Map<DecisionQualityLevel, number>();
  for (const decision of decisions) {
    counts.set(decision.qualityLevel, (counts.get(decision.qualityLevel) ?? 0) + 1);
  }

  return (
    <div className="grid grid-cols-3 gap-2 sm:grid-cols-6">
      {LEVELS.filter((level) => counts.has(level)).map((level) => (
        <div key={level} className="rounded border border-primary-blue/10 bg-surface p-2 text-center">
          <div className="text-xs text-primary-blue/70">{localize(QUALITY_LEVEL_LABELS, locale, level)}</div>
          <div className="text-lg font-semibold tabular-nums text-navy">{counts.get(level)}</div>
        </div>
      ))}
    </div>
  );
}
