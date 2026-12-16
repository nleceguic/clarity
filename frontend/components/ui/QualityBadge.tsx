"use client";

import type { DecisionQualityLevel } from "@/lib/api-client";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { QUALITY_LEVEL_LABELS, localize } from "@/lib/i18n/translations";
import { QUALITY_TOKENS, cssVar } from "@/lib/theme";
import { Badge } from "./Badge";
import { ConfidenceBadge, type ConfidenceBadgeProps } from "./ConfidenceBadge";

interface QualityBadgeProps {
  level: DecisionQualityLevel;
  /** Required: a quality label is never shown without the confidence of the classification. */
  confidence: ConfidenceBadgeProps;
}

export function QualityBadge({ level, confidence }: QualityBadgeProps) {
  const { locale } = useLocale();
  const tokens = QUALITY_TOKENS[level];
  return (
    <span className="inline-flex items-center gap-2" data-quality={level}>
      <Badge solid={{ background: cssVar(tokens.fill), color: cssVar(tokens.fg) }}>
        {localize(QUALITY_LEVEL_LABELS, locale, level)}
      </Badge>
      <ConfidenceBadge {...confidence} />
    </span>
  );
}
