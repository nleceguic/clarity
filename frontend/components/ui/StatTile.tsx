"use client";

import type { ReactNode } from "react";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { Card } from "./Card";

interface StatTileProps {
  label: string;
  /** null renders an explicit "not available" state rather than a blank or zero. */
  value: string | null;
  unavailableReason?: string;
  /** Context line under the value, e.g. a sample size. */
  hint?: string;
  /** Scores must carry their confidence: pass a ConfidenceBadge here. */
  confidence?: ReactNode;
}

export function StatTile({ label, value, unavailableReason, hint, confidence }: StatTileProps) {
  const { t } = useLocale();
  return (
    <Card className="flex flex-col gap-1">
      <span className="text-xs font-medium text-fg-secondary">{label}</span>
      {value !== null ? (
        <span className="text-2xl font-semibold tracking-tight tabular-nums text-fg">{value}</span>
      ) : (
        <span className="text-sm text-fg-muted">{unavailableReason ?? t("ui.notAvailable")}</span>
      )}
      {hint && <span className="text-xs tabular-nums text-fg-muted">{hint}</span>}
      {confidence && <div className="mt-1">{confidence}</div>}
    </Card>
  );
}
