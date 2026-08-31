"use client";

import type { PatternResponse } from "@/lib/api-client";
import { TaxonomyIcon } from "@/components/training/TaxonomyIcon";
import { parseRuleDescription } from "@/lib/training/parseRuleDescription";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { TAXONOMY_LABELS, localize } from "@/lib/i18n/translations";

interface RuleCardProps {
  pattern: PatternResponse;
  pending: boolean;
  onAccept: (preventionRuleId: string) => void;
}

export function RuleCard({ pattern, pending, onAccept }: RuleCardProps) {
  const { locale, t } = useLocale();
  const rule = pattern.preventionRule;

  if (!rule) {
    return null;
  }

  const { bodyParagraphs, goalLine } = parseRuleDescription(rule.description, true);

  return (
    <div className="space-y-3 rounded-lg border border-primary-blue/10 bg-surface p-4">
      <div className="flex items-center justify-between">
        <div className="flex items-center gap-2">
          <TaxonomyIcon taxonomyCode={pattern.taxonomyCode} />
          <span className="font-medium text-navy">{localize(TAXONOMY_LABELS, locale, pattern.taxonomyCode)}</span>
        </div>
        <span className="rounded-full bg-surface-muted px-2 py-0.5 text-xs text-primary-blue/70">
          {t("training.frequencyChip", { occurrences: pattern.occurrences, gamesSampled: pattern.gamesSampled })}
        </span>
      </div>

      <div className="text-sm text-navy">
        {bodyParagraphs.map((paragraph, index) => (
          <p key={index} className={index > 0 ? "mt-2" : undefined}>
            {paragraph}
          </p>
        ))}
      </div>

      {goalLine && (
        <div className="rounded-md border border-accent-blue/20 bg-accent-blue/5 p-3">
          <div className="text-xs font-semibold uppercase tracking-wide text-accent-blue">{t("training.goalLabel")}</div>
          <p className="mt-1 text-sm text-navy">{goalLine}</p>
        </div>
      )}

      <div className="flex justify-end">
        <button
          type="button"
          onClick={() => onAccept(rule.id)}
          disabled={pending}
          className="rounded bg-primary-blue px-3 py-1.5 text-sm text-white hover:bg-navy disabled:cursor-not-allowed disabled:opacity-50"
        >
          {t("training.acceptGoal")}
        </button>
      </div>
    </div>
  );
}
