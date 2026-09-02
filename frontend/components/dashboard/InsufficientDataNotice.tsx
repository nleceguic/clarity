"use client";

import { useLocale } from "@/lib/i18n/LocaleContext";

interface InsufficientDataNoticeProps {
  gamesSampled: number;
  minimumRequired: number;
  what: string;
}

/** Spec-required edge case: "not enough matches analyzed yet" must be an explicit state, never a blank/broken chart. */
export function InsufficientDataNotice({ gamesSampled, minimumRequired, what }: InsufficientDataNoticeProps) {
  const { t } = useLocale();
  return (
    <div className="rounded-lg border border-dashed border-primary-blue/30 bg-surface p-4 text-sm text-primary-blue/70">
      {t("insufficientData.notice", { what, gamesSampled, minimumRequired })}
    </div>
  );
}
