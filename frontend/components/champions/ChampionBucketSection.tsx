"use client";

import type { ChampionFitBucket, ChampionRecommendationResponse } from "@/lib/api-client";
import { useLocale } from "@/lib/i18n/LocaleContext";

interface ChampionBucketSectionProps {
  bucket: ChampionFitBucket;
  label: string;
  description: string;
  recommendations: ChampionRecommendationResponse[];
}

export function ChampionBucketSection({ label, description, recommendations }: ChampionBucketSectionProps) {
  const { t } = useLocale();
  return (
    <section className="rounded-lg border border-line bg-raised p-4">
      <h2 className="text-sm font-semibold tracking-wide text-fg-secondary">{label}</h2>
      <p className="mt-1 text-xs text-fg-muted">{description}</p>
      {recommendations.length === 0 ? (
        <p className="mt-2 text-sm text-fg-muted">{t("champions.emptyBucket")}</p>
      ) : (
        <ul className="mt-2 space-y-3">
          {recommendations.map((rec) => (
            <li key={rec.championId} className="border-t border-line pt-3 first:border-t-0 first:pt-0">
              <div className="font-medium text-fg">{rec.championName}</div>
              {/* "why"/"what to improve" prose composed client-side from structured fields only —
                  never an AI Coach call, per the phase's explicit constraint. */}
              <p className="mt-1 text-sm text-fg-secondary">{rec.reason}</p>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
