import type { TrainingGoalResponse } from "@/lib/api-client";

interface TrainingGoalCardProps {
  goal: TrainingGoalResponse | null;
}

export function TrainingGoalCard({ goal }: TrainingGoalCardProps) {
  if (!goal) {
    return (
      <div className="rounded-lg border border-dashed border-primary-blue/30 bg-surface p-4 text-sm text-primary-blue/60">
        No active training goal yet — accept a proposed prevention rule from a recurring pattern to start one.
      </div>
    );
  }

  return (
    <div className="rounded-lg border border-primary-blue/10 bg-surface p-4">
      <p className="text-navy">{goal.description}</p>
      <p className="mt-1 text-sm text-primary-blue/70">{goal.targetMetricDescription}</p>
      {goal.currentPatternSnapshot && (
        <p className="mt-2 text-xs text-primary-blue/60">
          Current trend: {goal.currentPatternSnapshot.trend} ({goal.currentPatternSnapshot.occurrences} occurrences)
        </p>
      )}
    </div>
  );
}
