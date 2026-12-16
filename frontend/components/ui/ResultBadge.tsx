"use client";

import { useLocale } from "@/lib/i18n/LocaleContext";
import { cssVar } from "@/lib/theme";
import { Badge } from "./Badge";

export function ResultBadge({ win }: { win: boolean }) {
  const { t } = useLocale();
  return (
    <Badge solid={win ? { background: cssVar("win"), color: cssVar("onWin") } : { background: cssVar("loss"), color: cssVar("onLoss") }}>
      {t(win ? "ui.win" : "ui.loss")}
    </Badge>
  );
}
