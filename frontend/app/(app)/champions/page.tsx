"use client";

import useSWR from "swr";
import { api } from "@/lib/api-client";
import { ChampionBucketSection } from "@/components/champions/ChampionBucketSection";
import type { ChampionFitBucket } from "@/lib/api-client";
import { useLocale } from "@/lib/i18n/LocaleContext";
import type { TranslationKey } from "@/lib/i18n/translations";

const BUCKETS: { bucket: ChampionFitBucket; labelKey: TranslationKey; descriptionKey: TranslationKey }[] = [
  { bucket: "BestFit", labelKey: "champions.bucket.BestFit.label", descriptionKey: "champions.bucket.BestFit.description" },
  { bucket: "Potential", labelKey: "champions.bucket.Potential.label", descriptionKey: "champions.bucket.Potential.description" },
  { bucket: "Challenge", labelKey: "champions.bucket.Challenge.label", descriptionKey: "champions.bucket.Challenge.description" },
  { bucket: "Avoid", labelKey: "champions.bucket.Avoid.label", descriptionKey: "champions.bucket.Avoid.description" },
];

export default function ChampionsPage() {
  const { t } = useLocale();
  const { data, error } = useSWR("champion-recommendations", api.getChampionRecommendations);

  if (error) {
    return <p className="text-severity-high">{t("champions.loadError")}</p>;
  }

  if (!data) {
    return <p className="text-primary-blue/60">{t("champions.loading")}</p>;
  }

  return (
    <div className="space-y-6">
      <h1 className="text-xl font-semibold text-navy">{t("champions.title")}</h1>
      {data.length === 0 && <p className="text-sm text-primary-blue/60">{t("champions.noneYet")}</p>}
      <div className="grid gap-4 sm:grid-cols-2">
        {BUCKETS.map(({ bucket, labelKey, descriptionKey }) => (
          <ChampionBucketSection
            key={bucket}
            bucket={bucket}
            label={t(labelKey)}
            description={t(descriptionKey)}
            recommendations={data.filter((rec) => rec.bucket === bucket)}
          />
        ))}
      </div>
    </div>
  );
}
