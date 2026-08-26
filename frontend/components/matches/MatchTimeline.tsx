import type { DecisionPointResponse, TimelineEventResponse } from "@/lib/api-client";
import { formatMmSs } from "@/lib/format";

const EVENT_LABELS: Record<string, string> = {
  CHAMPION_KILL: "Kill",
  ELITE_MONSTER_KILL: "Objective",
  WARD_PLACED: "Ward",
  WARD_KILLED: "Ward cleared",
  BUILDING_KILL: "Structure",
};

type TimelineMarker =
  | { kind: "event"; timestampMs: number; label: string }
  | { kind: "decision"; timestampMs: number; label: string; decisionId: string; hasError: boolean };

interface MatchTimelineProps {
  events: TimelineEventResponse[];
  decisions: DecisionPointResponse[];
  durationSeconds: number;
  onEventSelect: (decisionId: string) => void;
}

export function MatchTimeline({ events, decisions, durationSeconds, onEventSelect }: MatchTimelineProps) {
  const markers: TimelineMarker[] = [
    ...events.map(
      (event): TimelineMarker => ({
        kind: "event",
        timestampMs: event.timestamp,
        label: EVENT_LABELS[event.type] ?? event.type,
      }),
    ),
    ...decisions.map(
      (decision): TimelineMarker => ({
        kind: "decision",
        timestampMs: decision.timestampMs,
        label: decision.type,
        decisionId: decision.id,
        hasError: decision.errors.length > 0,
      }),
    ),
  ].sort((a, b) => a.timestampMs - b.timestampMs);

  return (
    <div className="overflow-x-auto rounded-lg border border-primary-blue/10 bg-surface p-4">
      <div className="relative h-2 rounded bg-primary-blue/10" style={{ minWidth: `${durationSeconds}px` }}>
        {markers.map((marker, index) => {
          const leftPercent = (marker.timestampMs / 1000 / durationSeconds) * 100;
          const isDecision = marker.kind === "decision";
          return (
            <button
              key={index}
              type="button"
              onClick={() => isDecision && onEventSelect(marker.decisionId)}
              style={{ left: `${leftPercent}%` }}
              className={`absolute -top-1 h-4 w-4 -translate-x-1/2 rounded-full border-2 border-surface text-[0px] hover:z-10 hover:text-xs hover:text-navy ${
                isDecision ? (marker.hasError ? "bg-severity-high" : "bg-accent-blue") : "bg-primary-blue/40"
              }`}
              title={`${formatMmSs(marker.timestampMs)} — ${marker.label}`}
            >
              {formatMmSs(marker.timestampMs)} — {marker.label}
            </button>
          );
        })}
      </div>
    </div>
  );
}
