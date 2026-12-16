"use client";

import Link from "next/link";
import useSWR, { type SWRResponse } from "swr";
import { api, type MatchSummaryResponse } from "@/lib/api-client";
import { MatchCard } from "@/components/matches/MatchCard";
import { EmptyState } from "@/components/ui/EmptyState";
import { ErrorState } from "@/components/ui/ErrorState";
import { SectionHeader } from "@/components/ui/SectionHeader";
import { Skeleton } from "@/components/ui/Skeleton";
import { FOCUS_RING } from "@/components/ui/focus";
import { useLocale } from "@/lib/i18n/LocaleContext";

export default function MatchesPage() {
  const { t } = useLocale();
  const matches = useSWR("matches", api.getMatches);

  return (
    <div className="space-y-6">
      <SectionHeader as="h1" title={t("matches.title")} />
      <MatchList matches={matches} />
    </div>
  );
}

function MatchList({ matches }: { matches: SWRResponse<MatchSummaryResponse[]> }) {
  const { t } = useLocale();

  if (matches.error) {
    return <ErrorState message={t("matches.loadError")} onRetry={() => void matches.mutate()} />;
  }
  if (!matches.data) {
    return (
      <div className="space-y-2">
        {Array.from({ length: 5 }, (_, i) => (
          <Skeleton key={i} className="h-[74px] w-full" />
        ))}
      </div>
    );
  }
  if (matches.data.length === 0) {
    return (
      <EmptyState
        title={t("matches.emptyTitle")}
        body={t("matches.emptyBody")}
        action={
          <Link
            href="/"
            className={`inline-flex h-9 items-center rounded-md bg-accent px-4 text-sm font-medium text-on-accent hover:bg-accent-hover ${FOCUS_RING}`}
          >
            {t("matches.emptyAction")}
          </Link>
        }
      />
    );
  }
  return (
    <ul className="space-y-2">
      {matches.data.map((match) => (
        <li key={match.matchId}>
          <MatchCard match={match} />
        </li>
      ))}
    </ul>
  );
}
