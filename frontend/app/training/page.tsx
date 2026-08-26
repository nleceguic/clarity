"use client";

import useSWR from "swr";
import { api } from "@/lib/api-client";
import { TrainingGoalCard } from "@/components/training/TrainingGoalCard";

export default function TrainingPage() {
  const training = useSWR("training-current", api.getTrainingCurrent);
  const patterns = useSWR("patterns", api.getPatterns);

  if (training.error || patterns.error) {
    return <p className="text-severity-high">Could not load training data right now.</p>;
  }

  if (!training.data || !patterns.data) {
    return <p className="text-primary-blue/60">Loading training…</p>;
  }

  const activeGoal = training.data[0] ?? null;
  const activeGoalTaxonomyCodes = new Set(
    training.data
      .map((g) => g.currentPatternSnapshot?.taxonomyCode)
      .filter((code): code is string => code !== undefined),
  );
  const proposable = (patterns.data.patterns ?? []).filter(
    (p) => p.preventionRule?.isActive === false && !activeGoalTaxonomyCodes.has(p.taxonomyCode),
  );

  async function accept(preventionRuleId: string) {
    await api.createTrainingGoal({ preventionRuleId });
    await training.mutate();
  }

  return (
    <div className="space-y-6">
      <h1 className="text-xl font-semibold text-navy">Training</h1>
      <TrainingGoalCard goal={activeGoal} />

      {proposable.length > 0 && (
        <div className="space-y-2">
          <h2 className="text-sm font-medium text-primary-blue">Proposed prevention rules</h2>
          {proposable.map((pattern) => (
            <div key={pattern.id} className="flex items-center justify-between rounded-lg border border-primary-blue/10 bg-surface p-4">
              <p className="text-sm text-navy">{pattern.preventionRule?.description}</p>
              <button
                type="button"
                onClick={() => pattern.preventionRule && accept(pattern.preventionRule.id)}
                className="rounded bg-primary-blue px-3 py-1.5 text-sm text-white hover:bg-navy"
              >
                Accept as goal
              </button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
