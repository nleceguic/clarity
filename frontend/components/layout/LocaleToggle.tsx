"use client";

import { useLocale } from "@/lib/i18n/LocaleContext";
import { LOCALES } from "@/lib/i18n/translations";
import { FOCUS_RING } from "@/components/ui/focus";

export function LocaleToggle({ className = "" }: { className?: string }) {
  const { locale, setLocale, t } = useLocale();

  return (
    <div role="group" aria-label={t("nav.language")} className={`flex items-center rounded-full border border-line-strong text-xs ${className}`}>
      {LOCALES.map((option) => (
        <button
          key={option}
          type="button"
          lang={option}
          aria-label={t(option === "en" ? "locale.en" : "locale.es")}
          aria-pressed={locale === option}
          onClick={() => setLocale(option)}
          className={`rounded-full px-2.5 py-1 uppercase transition-colors ${FOCUS_RING} ${
            locale === option ? "bg-accent text-on-accent" : "text-fg-secondary hover:text-fg"
          }`}
        >
          {option}
        </button>
      ))}
    </div>
  );
}
