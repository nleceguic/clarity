"use client";

import Link from "next/link";
import useSWR from "swr";
import { api } from "@/lib/api-client";
import { StatCard } from "@/components/dashboard/StatCard";
import { InsufficientDataNotice } from "@/components/dashboard/InsufficientDataNotice";
import { formatDate, formatPercent } from "@/lib/format";

export default function DashboardPage() {
  const profile = useSWR("player-profile", api.getPlayerProfile);
  const patterns = useSWR("patterns", api.getPatterns);
  const strengths = useSWR("strengths", api.getStrengths);
  const training = useSWR("training-current", api.getTrainingCurrent);
  const matches = useSWR("matches", api.getMatches);

  if (profile.error || patterns.error || strengths.error || training.error || matches.error) {
    return <p className="text-severity-high">Could not load your dashboard right now. Please try again shortly.</p>;
  }

  if (!profile.data || !patterns.data || !strengths.data || !training.data || !matches.data) {
    return <p className="text-primary-blue/60">Loading dashboard…</p>;
  }

  const topPattern = patterns.data.isAvailable ? patterns.data.patterns?.[0] : undefined;
  const topStrength = strengths.data.isAvailable ? strengths.data.strengths?.[0] : undefined;
  const currentFocus = training.data[0];
  const hasNoPatterns = patterns.data.isAvailable && (patterns.data.patterns?.length ?? 0) === 0;

  return (
    <div className="space-y-6">
      <h1 className="text-xl font-semibold text-navy">Dashboard</h1>

      <div className="grid grid-cols-2 gap-4 sm:grid-cols-3">
        <StatCard
          label="Winrate"
          value={profile.data.isAvailable && profile.data.winRate !== null ? formatPercent(profile.data.winRate) : null}
          unavailableReason={profile.data.unavailableReason ?? undefined}
        />
        {/* No backend aggregate exists for this yet — see plan's research notes. Disclosed to the
            product owner rather than fabricated client-side or silently dropped. */}
        <StatCard label="Decision quality" value={null} unavailableReason="not yet available from the API" />
        <StatCard label="Top strength" value={topStrength?.category ?? null} unavailableReason="not enough data yet" />
        <StatCard
          label="Top weakness"
          value={topPattern?.taxonomyCode ?? null}
          unavailableReason="not enough data yet"
        />
        <StatCard
          label="Current focus"
          value={currentFocus?.targetMetricDescription ?? null}
          unavailableReason="no active training goal"
        />
        <StatCard
          label="Most improved"
          value={
            currentFocus?.currentPatternSnapshot?.trend === "Decreasing" ? currentFocus.targetMetricDescription : null
          }
          unavailableReason="no improving pattern yet"
        />
      </div>

      {!patterns.data.isAvailable && (
        <InsufficientDataNotice
          what="recurring patterns"
          gamesSampled={patterns.data.gamesSampled ?? 0}
          minimumRequired={patterns.data.minimumRequired ?? 10}
        />
      )}
      {!strengths.data.isAvailable && (
        <InsufficientDataNotice
          what="strength patterns"
          gamesSampled={strengths.data.gamesSampled ?? 0}
          minimumRequired={strengths.data.minimumRequired ?? 10}
        />
      )}
      {hasNoPatterns && (
        <p className="text-sm text-primary-blue/60">
          No recurring patterns identified yet — check back after more matches are analyzed.
        </p>
      )}
      {topPattern && (
        <div className="rounded-lg border border-primary-blue/10 bg-surface p-4">
          <h2 className="text-sm font-medium text-primary-blue">Recurring pattern</h2>
          <p className="mt-1 text-navy">
            {topPattern.taxonomyCode} — {topPattern.occurrences} times across {topPattern.gamesAffected} of{" "}
            {topPattern.gamesSampled} games ({topPattern.trend}).
          </p>
        </div>
      )}

      <section className="space-y-2">
        <h2 className="text-sm font-medium text-primary-blue">Recent matches</h2>
        {matches.data.length === 0 ? (
          <p className="text-sm text-primary-blue/60">No matches analyzed yet.</p>
        ) : (
          <div className="space-y-2">
            {matches.data.map((m) => (
              <Link
                key={m.matchId}
                href={`/matches/${m.matchId}`}
                className="flex items-center justify-between rounded-lg border border-primary-blue/10 bg-surface p-4 hover:bg-surface-muted"
              >
                <span className="font-medium text-navy">{m.win ? "Victory" : "Defeat"} — Champion {m.championId}</span>
                <span className="text-sm text-primary-blue/70">{formatDate(m.gameStartUtc)}</span>
              </Link>
            ))}
          </div>
        )}
      </section>
    </div>
  );
}
