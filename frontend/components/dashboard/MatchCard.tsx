"use client";

import Link from "next/link";
import type { MatchSummaryResponse } from "@/lib/api-client";
import { ChampionPortrait } from "@/components/dashboard/ChampionPortrait";
import { formatDate } from "@/lib/format";
import { useLocale } from "@/lib/i18n/LocaleContext";

interface MatchCardProps {
  match: MatchSummaryResponse;
}

export function MatchCard({ match }: MatchCardProps) {
  const { locale, t } = useLocale();

  return (
    <Link
      href={`/matches/${match.matchId}`}
      className="flex items-center gap-3 rounded-lg border border-primary-blue/10 bg-surface p-4 hover:bg-surface-muted"
    >
      <ChampionPortrait championId={match.championId} championName={match.championName} />
      <div className="flex-1">
        <div className="font-medium text-navy">{match.championName}</div>
        <div className="text-sm text-primary-blue/70">{formatDate(match.gameStartUtc, locale)}</div>
      </div>
      <span
        className={
          match.win
            ? "rounded-full bg-severity-low/10 px-2 py-0.5 text-xs font-semibold text-severity-low"
            : "rounded-full bg-severity-high/10 px-2 py-0.5 text-xs font-semibold text-severity-high"
        }
      >
        {match.win ? t("dashboard.victory") : t("dashboard.defeat")}
      </span>
    </Link>
  );
}
