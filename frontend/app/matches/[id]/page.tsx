"use client";

import { use, useState } from "react";
import useSWR from "swr";
import { api } from "@/lib/api-client";
import { DecisionQualityBreakdown } from "@/components/matches/DecisionQualityBreakdown";
import { MatchTimeline } from "@/components/matches/MatchTimeline";
import { ReplayButton } from "@/components/matches/ReplayButton";
import { formatDate } from "@/lib/format";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { ROLE_LABELS, TAXONOMY_LABELS, DECISION_TYPE_LABELS, QUALITY_LEVEL_LABELS, localize } from "@/lib/i18n/translations";

const SEVERITY_CLASSES: Record<string, string> = {
  High: "text-severity-high",
  Medium: "text-severity-medium",
  Low: "text-severity-low",
};

export default function MatchReportPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = use(params);
  const { locale, t } = useLocale();
  const match = useSWR(["match", id], () => api.getMatch(id));
  const decisions = useSWR(["decisions", id], () => api.getDecisions(id));
  const insights = useSWR(["insights", id], () => api.getInsights(id));
  const timeline = useSWR(["timeline", id], () => api.getTimeline(id));
  const [highlightedDecisionId, setHighlightedDecisionId] = useState<string | null>(null);

  if (match.error || decisions.error || insights.error || timeline.error) {
    return <p className="text-severity-high">{t("match.notFound")}</p>;
  }

  if (!match.data || !decisions.data || !insights.data || !timeline.data) {
    return <p className="text-primary-blue/60">{t("match.loading")}</p>;
  }

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-xl font-semibold text-navy">
            {match.data.win ? t("dashboard.victory") : t("dashboard.defeat")} — {formatDate(match.data.gameStartUtc, locale)}
          </h1>
          <p className="text-sm text-primary-blue/70">
            {match.data.championName} · {localize(ROLE_LABELS, locale, match.data.role)} · {Math.round(match.data.durationSeconds / 60)}{" "}
            {t("match.minutesAbbrev")}
          </p>
        </div>
        <ReplayButton matchId={id} />
      </div>

      <section>
        <h2 className="text-sm font-medium text-primary-blue">{t("match.decisionQualityBreakdown")}</h2>
        <div className="mt-2">
          <DecisionQualityBreakdown decisions={decisions.data} />
        </div>
      </section>

      {timeline.data.isAvailable ? (
        <section>
          <h2 className="text-sm font-medium text-primary-blue">{t("match.timeline")}</h2>
          <MatchTimeline
            events={timeline.data.events ?? []}
            decisions={decisions.data}
            durationSeconds={match.data.durationSeconds}
            onEventSelect={(decisionId) => {
              setHighlightedDecisionId(decisionId);
              document.getElementById(`decision-${decisionId}`)?.scrollIntoView({ behavior: "smooth", block: "center" });
            }}
          />
        </section>
      ) : (
        <p className="text-sm text-primary-blue/60">{timeline.data.unavailableReason}</p>
      )}

      <section className="space-y-2">
        <h2 className="text-sm font-medium text-primary-blue">{t("match.decisions")}</h2>
        {decisions.data.map((decision) => (
          <div
            key={decision.id}
            id={`decision-${decision.id}`}
            className={`rounded-lg border p-4 transition-colors ${
              highlightedDecisionId === decision.id
                ? "border-accent-blue bg-accent-blue/10"
                : "border-primary-blue/10 bg-surface"
            }`}
          >
            <div className="flex items-center justify-between">
              <span className="font-medium text-navy">{localize(DECISION_TYPE_LABELS, locale, decision.type)}</span>
              <span className="text-sm text-primary-blue/70">{localize(QUALITY_LEVEL_LABELS, locale, decision.qualityLevel)}</span>
            </div>
            {decision.errors.map((error, index) => (
              <p key={index} className={`mt-1 text-sm ${SEVERITY_CLASSES[error.severity] ?? "text-severity-high"}`}>
                {localize(TAXONOMY_LABELS, locale, error.taxonomyCode)}
                {error.probableCause ? ` — ${error.probableCause}` : ""}
              </p>
            ))}
            {decision.strengths.map((strength, index) => (
              <p key={index} className="mt-1 text-sm text-severity-low">
                {strength.category}
              </p>
            ))}
          </div>
        ))}
      </section>

      <section className="space-y-2">
        <h2 className="text-sm font-medium text-primary-blue">{t("match.keyMoments")}</h2>
        {insights.data.length === 0 ? (
          <p className="text-sm text-primary-blue/60">{t("match.noInsights")}</p>
        ) : (
          insights.data.map((insight) => (
            <p key={insight.id} className="text-sm text-navy">
              {insight.summary}
            </p>
          ))
        )}
      </section>
    </div>
  );
}
