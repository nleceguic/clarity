"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { LOCALES, translations, type Locale, type TranslationKey } from "./translations";
import { getAccessToken } from "@/lib/auth";
import { api } from "@/lib/api-client";

const STORAGE_KEY = "clarity.locale";

function readStoredLocale(): Locale {
  if (typeof window === "undefined") {
    return "en";
  }
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY);
    return (LOCALES as string[]).includes(stored ?? "") ? (stored as Locale) : "en";
  } catch {
    return "en";
  }
}

interface LocaleContextValue {
  locale: Locale;
  setLocale: (locale: Locale) => void;
  t: (key: TranslationKey, params?: Record<string, string | number>) => string;
}

const LocaleContext = createContext<LocaleContextValue | null>(null);

function interpolate(template: string, params?: Record<string, string | number>): string {
  if (!params) {
    return template;
  }
  return template.replace(/\{(\w+)\}/g, (match, key) => (key in params ? String(params[key]) : match));
}

export function LocaleProvider({ children }: { children: ReactNode }) {
  const [locale, setLocaleState] = useState<Locale>("en");

  useEffect(() => {
    /* eslint-disable-next-line react-hooks/set-state-in-effect --
       localStorage is a browser-only external system unavailable during SSR/hydration (same
       exception AuthGuard's own effect documents) — this effect exists specifically to synchronize
       with it once mounted. */
    setLocaleState(readStoredLocale());
  }, []);

  useEffect(() => {
    document.documentElement.lang = locale;
  }, [locale]);

  const setLocale = useCallback((next: Locale) => {
    setLocaleState(next);
    try {
      window.localStorage.setItem(STORAGE_KEY, next);
    } catch {
      // Best-effort persistence only — a private-browsing/storage-blocked session just resets to
      // English on the next page load rather than crashing.
    }

    // Also persist server-side (fire-and-forget, only when logged in) so Clarity.Worker's scheduled
    // batch — which has no per-request locale to read — can still generate AI content in the
    // player's chosen language instead of always falling back to English.
    if (getAccessToken()) {
      void api.setPreferredLocale(next).catch(() => {
        // Best-effort — the toggle itself already worked; a failed sync just means the next
        // scheduled batch run uses whatever locale was last successfully persisted.
      });
    }
  }, []);

  const t = useCallback(
    (key: TranslationKey, params?: Record<string, string | number>) => interpolate(translations[locale][key] ?? key, params),
    [locale],
  );

  const value = useMemo(() => ({ locale, setLocale, t }), [locale, setLocale, t]);

  return <LocaleContext.Provider value={value}>{children}</LocaleContext.Provider>;
}

export function useLocale(): LocaleContextValue {
  const context = useContext(LocaleContext);
  if (!context) {
    throw new Error("useLocale must be used within a LocaleProvider");
  }
  return context;
}
