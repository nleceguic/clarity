"use client";

import Link from "next/link";
import type { MatchSummaryResponse } from "@/lib/api-client";
import { ChampionPortrait } from "@/components/dashboard/ChampionPortrait";
import { ResultBadge } from "@/components/ui/ResultBadge";
import { FOCUS_RING } from "@/components/ui/focus";
import { formatDate } from "@/lib/format";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { ROLE_LABELS, localize } from "@/lib/i18n/translations";

interface MatchCardProps {
  match: MatchSummaryResponse;
}

// GET /api/v1/matches carries no decision count or aggregate decision quality, so the card shows
// neither rather than estimating them.
export function MatchCard({ match }: MatchCardProps) {
  const { locale, t } = useLocale();
  const minutes = Math.round(match.durationSeconds / 60);
  // Participant rows ingested before champion names were stored carry an empty name.
  const championName = match.championName.trim() || t("ui.unknown");

  return (
    <Link
      href={`/matches/${match.matchId}`}
      className={`flex items-center gap-3 rounded-lg border border-line bg-raised p-4 transition-colors hover:bg-overlay ${FOCUS_RING}`}
    >
      <ChampionPortrait championId={match.championId} championName={championName} />
      <div className="min-w-0 flex-1">
        <div className="truncate font-medium text-fg">{championName}</div>
        <div className="text-sm text-fg-secondary">
          <time dateTime={match.gameStartUtc}>{formatDate(match.gameStartUtc, locale)}</time>
          {" · "}
          {t("matches.duration", { minutes })}
          {" · "}
          {localize(ROLE_LABELS, locale, match.role)}
        </div>
      </div>
      <ResultBadge win={match.win} />
    </Link>
  );
}
