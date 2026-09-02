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
    <section className="rounded-lg border border-primary-blue/10 bg-surface p-4">
      <h2 className="text-sm font-semibold tracking-wide text-primary-blue">{label}</h2>
      <p className="mt-1 text-xs text-primary-blue/60">{description}</p>
      {recommendations.length === 0 ? (
        <p className="mt-2 text-sm text-primary-blue/50">{t("champions.emptyBucket")}</p>
      ) : (
        <ul className="mt-2 space-y-3">
          {recommendations.map((rec) => (
            <li key={rec.championId} className="border-t border-primary-blue/5 pt-3 first:border-t-0 first:pt-0">
              <div className="font-medium text-navy">{rec.championName}</div>
              {/* "why"/"what to improve" prose composed client-side from structured fields only —
                  never an AI Coach call, per the phase's explicit constraint. */}
              <p className="mt-1 text-sm text-primary-blue/80">{rec.reason}</p>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
