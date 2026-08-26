"use client";

import useSWR from "swr";
import { api } from "@/lib/api-client";
import { ChampionBucketSection } from "@/components/champions/ChampionBucketSection";
import type { ChampionFitBucket } from "@/lib/api-client";

const BUCKETS: { bucket: ChampionFitBucket; label: string }[] = [
  { bucket: "BestFit", label: "BEST FIT" },
  { bucket: "Potential", label: "POTENTIAL" },
  { bucket: "Challenge", label: "CHALLENGE" },
  { bucket: "Avoid", label: "AVOID" },
];

export default function ChampionsPage() {
  const { data, error } = useSWR("champion-recommendations", api.getChampionRecommendations);

  if (error) {
    return <p className="text-severity-high">Could not load champion recommendations right now.</p>;
  }

  if (!data) {
    return <p className="text-primary-blue/60">Loading champion recommendations…</p>;
  }

  return (
    <div className="space-y-6">
      <h1 className="text-xl font-semibold text-navy">Champion Advisor</h1>
      {data.length === 0 && (
        <p className="text-sm text-primary-blue/60">
          No champion recommendations yet — generation runs once enough matches are analyzed.
        </p>
      )}
      <div className="grid gap-4 sm:grid-cols-2">
        {BUCKETS.map(({ bucket, label }) => (
          <ChampionBucketSection
            key={bucket}
            bucket={bucket}
            label={label}
            recommendations={data.filter((rec) => rec.bucket === bucket)}
          />
        ))}
      </div>
    </div>
  );
}
