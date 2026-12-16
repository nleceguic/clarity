"use client";

import { useState } from "react";
import useSWR from "swr";
import { api } from "@/lib/api-client";
import { TrainingGoalCard } from "@/components/training/TrainingGoalCard";
import { RuleCard } from "@/components/training/RuleCard";
import { SectionHeader } from "@/components/ui/SectionHeader";
import { useLocale } from "@/lib/i18n/LocaleContext";

// Interim content: the training page as it was before C1 (active goal and proposed rules), so
// /training keeps working through its redirect. C6 replaces it with the patterns screen.
export default function PatternsPage() {
  const { t } = useLocale();
  const training = useSWR("training-current", api.getTrainingCurrent);
  const patterns = useSWR("patterns", api.getPatterns);
  const [pendingRuleId, setPendingRuleId] = useState<string | null>(null);
  const [acceptError, setAcceptError] = useState<string | null>(null);

  if (training.error || patterns.error) {
    return <p className="text-severity-high">{t("training.loadError")}</p>;
  }

  if (!training.data || !patterns.data) {
    return <p className="text-primary-blue/60">{t("training.loading")}</p>;
  }

  const activeGoal = training.data[0] ?? null;
  const activeGoalTaxonomyCodes = new Set(
    training.data
      .map((g) => g.currentPatternSnapshot?.taxonomyCode)
      .filter((code): code is string => code !== undefined),
  );
  // PreventionRule.isActive means "still a valid, non-retired recommendation" (defaults true,
  // flips false only once retired) — not "already adopted as a goal". A rule is proposable when
  // it's still active AND the player hasn't already accepted a goal for that pattern's taxonomy.
  const proposable = (patterns.data.patterns ?? []).filter(
    (p) => p.preventionRule?.isActive === true && !activeGoalTaxonomyCodes.has(p.taxonomyCode),
  );

  async function accept(preventionRuleId: string) {
    setPendingRuleId(preventionRuleId);
    setAcceptError(null);
    try {
      await api.createTrainingGoal({ preventionRuleId });
      await training.mutate();
    } catch {
      setAcceptError(t("training.acceptError"));
    } finally {
      setPendingRuleId(null);
    }
  }

  return (
    <div className="space-y-6">
      <SectionHeader as="h1" title={t("patterns.title")} />
      <TrainingGoalCard goal={activeGoal} />

      {proposable.length > 0 && (
        <div className="space-y-2">
          <h2 className="text-sm font-medium text-primary-blue">{t("training.proposedRules")}</h2>
          {acceptError && <p className="text-sm text-severity-high">{acceptError}</p>}
          {proposable.map((pattern) => (
            <RuleCard
              key={pattern.id}
              pattern={pattern}
              pending={pendingRuleId === pattern.preventionRule?.id}
              onAccept={accept}
            />
          ))}
        </div>
      )}
    </div>
  );
}
