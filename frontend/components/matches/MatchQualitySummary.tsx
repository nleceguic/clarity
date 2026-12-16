"use client";

import type { MatchSummaryResponse } from "@/lib/api-client";
import { Badge } from "@/components/ui/Badge";
import { ConfidenceBadge } from "@/components/ui/ConfidenceBadge";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { QUALITY_LEVEL_LABELS, localize } from "@/lib/i18n/translations";
import { QUALITY_TOKENS, cssVar } from "@/lib/theme";

type MatchQualitySummaryProps = {
  match: Pick<MatchSummaryResponse, "decisionCount" | "qualityDistribution" | "qualityConfidence">;
};

/** A match's decision count and its split by quality level, best level first as in the match report. */
export function MatchQualitySummary({ match }: MatchQualitySummaryProps) {
  const { locale, t } = useLocale();
  const { decisionCount, qualityDistribution, qualityConfidence } = match;

  if (decisionCount === null || decisionCount === 0) {
    return (
      <p className="mt-2 text-xs text-fg-muted">{t(decisionCount === null ? "matches.notAnalyzed" : "matches.noDecisions")}</p>
    );
  }

  return (
    <div className="mt-2 flex flex-wrap items-center gap-x-3 gap-y-1.5">
      <span className="text-xs text-fg-secondary">
        {decisionCount === 1 ? t("matches.decisionCountOne") : t("matches.decisionCount", { count: decisionCount })}
      </span>
      {/* Quality is never shown without its confidence. */}
      {qualityConfidence !== null && (
        <>
          <span className="flex flex-wrap gap-1.5">
            {[...qualityDistribution].reverse().map(({ qualityLevel, count }) => (
              <Badge
                key={qualityLevel}
                solid={{ background: cssVar(QUALITY_TOKENS[qualityLevel].fill), color: cssVar(QUALITY_TOKENS[qualityLevel].fg) }}
              >
                {`${count} ${localize(QUALITY_LEVEL_LABELS, locale, qualityLevel)}`}
              </Badge>
            ))}
          </span>
          <ConfidenceBadge value={qualityConfidence} />
        </>
      )}
    </div>
  );
}
