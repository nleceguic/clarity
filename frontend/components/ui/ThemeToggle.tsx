"use client";

import { useSyncExternalStore } from "react";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { DEFAULT_THEME, getTheme, setTheme, subscribeTheme, type ThemeMode } from "@/lib/theme-mode";

const MODES: ThemeMode[] = ["dark", "light"];

export function ThemeToggle({ className = "" }: { className?: string }) {
  const { t } = useLocale();
  const theme = useSyncExternalStore(subscribeTheme, getTheme, () => DEFAULT_THEME);

  return (
    <div role="group" aria-label={t("theme.toggleLabel")} className={`flex items-center rounded-full border border-white/20 text-xs ${className}`}>
      {MODES.map((mode) => (
        <button
          key={mode}
          type="button"
          onClick={() => setTheme(mode)}
          aria-pressed={theme === mode}
          className={`rounded-full px-2.5 py-1 transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus ${
            theme === mode ? "bg-white text-navy" : "text-white/70 hover:text-white"
          }`}
        >
          {t(mode === "dark" ? "theme.dark" : "theme.light")}
        </button>
      ))}
    </div>
  );
}
