"use client";

import { useLocale } from "@/lib/i18n/LocaleContext";
import { cssVar, type TokenName } from "@/lib/theme";

interface ProgressBarProps {
  label: string;
  /** 0–1, or null when the value is unknown: the bar then stays empty and says so. */
  value: number | null;
  showValue?: boolean;
  color?: TokenName;
}

export function ProgressBar({ label, value, showValue = true, color = "accent" }: ProgressBarProps) {
  const { t } = useLocale();
  const known = value !== null;
  const clamped = known ? Math.min(1, Math.max(0, value)) : 0;
  const percent = Math.round(clamped * 100);
  return (
    <div className="flex flex-col gap-1">
      <div className="flex items-baseline justify-between text-xs">
        <span className="text-fg-secondary">{label}</span>
        {showValue && <span className="tabular-nums text-fg">{known ? `${percent}%` : t("ui.unknown")}</span>}
      </div>
      <div
        role="progressbar"
        aria-label={label}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={known ? percent : undefined}
        aria-valuetext={known ? `${percent}%` : t("ui.unknown")}
        className={`h-1.5 overflow-hidden rounded-full ${known ? "bg-line" : "border border-dashed border-line-strong"}`}
      >
        {known && <div className="h-full rounded-full" style={{ width: `${percent}%`, backgroundColor: cssVar(color) }} />}
      </div>
    </div>
  );
}
