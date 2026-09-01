"use client";

import { useState } from "react";
import { championPortraitUrl } from "@/lib/champions/dataDragonIds";

interface ChampionPortraitProps {
  championId: number;
  championName: string;
  size?: number;
}

/** Real Data Dragon champion portrait when available; falls back to a lettered avatar circle for an
 * unmapped championId or a failed image load (network/CDN issue) — same visual shape either way, so
 * callers never need to branch on which case they're in. */
export function ChampionPortrait({ championId, championName, size = 40 }: ChampionPortraitProps) {
  const [failed, setFailed] = useState(false);
  const url = championPortraitUrl(championId);
  const style = { width: size, height: size };

  if (!url || failed) {
    const initials = championName.slice(0, 2).toUpperCase();
    return (
      <div
        style={style}
        className="flex shrink-0 items-center justify-center rounded-full bg-accent-blue/10 text-xs font-semibold text-primary-blue"
      >
        {initials}
      </div>
    );
  }

  return (
    <>
      {/* eslint-disable-next-line @next/next/no-img-element -- external CDN host (ddragon.leagueoflegends.com)
         not configured in next.config.ts; see this plan's Global Constraints for why next/image is out of
         scope here. */}
      <img
        src={url}
        alt={championName}
        width={size}
        height={size}
        style={style}
        className="shrink-0 rounded-full object-cover"
        onError={() => setFailed(true)}
      />
    </>
  );
}
