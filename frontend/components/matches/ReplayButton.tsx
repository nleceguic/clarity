"use client";

import { useLocale } from "@/lib/i18n/LocaleContext";

/**
 * Phase 17 (Desktop Agent) will report whether a local .rofl file matching this match exists.
 * Until that signal exists, this always returns false — the button is hidden entirely (never a
 * disabled/broken link), per the phase's explicit instruction. Swap this function's body for a
 * real desktop-agent check in Phase 17; no other file needs to change.
 */
function hasLocalReplayAvailable(_matchId: string): boolean {
  return false;
}

export function ReplayButton({ matchId }: { matchId: string }) {
  const { t } = useLocale();
  if (!hasLocalReplayAvailable(matchId)) {
    return null;
  }

  return (
    <button type="button" className="rounded bg-accent-blue px-3 py-1.5 text-sm text-white hover:bg-primary-blue">
      {t("match.replayButton")}
    </button>
  );
}
