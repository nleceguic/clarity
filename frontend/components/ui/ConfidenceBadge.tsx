"use client";

import { useLocale } from "@/lib/i18n/LocaleContext";
import { confidenceLevel, type ConfidenceLevel } from "@/lib/confidence";
import { cssVar } from "@/lib/theme";

export type { ConfidenceLevel };

const FILLED: Record<ConfidenceLevel, number> = { high: 3, medium: 2, low: 1 };
const COLOR = { high: "confidenceHigh", medium: "confidenceMedium", low: "confidenceLow" } as const;

/**
 * Pass the 0–1 confidence as `value` (the level is derived and the percentage shown), or a bare
 * `level` when no number exists.
 */
export type ConfidenceBadgeProps = { value: number; level?: never } | { level: ConfidenceLevel; value?: never };

export function ConfidenceBadge(props: ConfidenceBadgeProps) {
  const { t } = useLocale();
  const value = props.value;
  const level = value !== undefined ? confidenceLevel(value) : props.level!;
  const color = cssVar(COLOR[level]);
  return (
    <span className="inline-flex items-center gap-1.5 whitespace-nowrap text-xs" style={{ color }} data-level={level}>
      <span aria-hidden="true" className="inline-flex gap-0.5">
        {[0, 1, 2].map((i) => (
          <span
            key={i}
            className="size-1.5 rounded-full border"
            style={{ borderColor: color, backgroundColor: i < FILLED[level] ? color : "transparent" }}
          />
        ))}
      </span>
      <span>
        {t(`ui.confidence.${level}`)}
        {value !== undefined && <span className="tabular-nums"> · {Math.round(value * 100)}%</span>}
      </span>
    </span>
  );
}
