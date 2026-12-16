"use client";

import { useCallback, useEffect, useState, type ReactNode } from "react";
import { usePathname, useRouter } from "next/navigation";
import { getAccessToken, getRefreshToken, loginUrl, refreshAccessToken } from "@/lib/auth";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { ErrorState } from "@/components/ui/ErrorState";
import { ShellSkeleton } from "./ShellSkeleton";

type GuardState = "checking" | "authenticated" | "unavailable";

/**
 * Wraps every signed-in route. Renders the shell skeleton (never a blank screen) until a session is
 * confirmed. With only a refresh token left it refreshes first; when that is rejected, or there is
 * no session at all, it sends the user to /login with the current URL to come back to. An expired
 * access token met later, by any request, is refreshed by apiFetch.
 */
export function AuthGuard({ children }: { children: ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const { t } = useLocale();
  const [state, setState] = useState<GuardState>("checking");
  const [attempt, setAttempt] = useState(0);

  const retry = useCallback(() => {
    setState("checking");
    setAttempt((n) => n + 1);
  }, []);

  useEffect(() => {
    let cancelled = false;
    const toLogin = () => router.replace(loginUrl(window.location.pathname + window.location.search));

    /* eslint-disable react-hooks/set-state-in-effect --
       localStorage (via getAccessToken) is a browser-only external system unavailable during
       SSR/hydration: this effect exists to synchronize with it once mounted. */
    if (getAccessToken()) {
      setState("authenticated");
      return;
    }
    /* eslint-enable react-hooks/set-state-in-effect */
    if (!getRefreshToken()) {
      toLogin();
      return;
    }
    refreshAccessToken().then(
      (token) => {
        if (cancelled) return;
        if (token) setState("authenticated");
        else toLogin();
      },
      () => {
        if (!cancelled) setState("unavailable");
      },
    );
    return () => {
      cancelled = true;
    };
  }, [pathname, router, attempt]);

  if (state === "authenticated") return <>{children}</>;
  if (state === "unavailable") {
    return (
      <ShellSkeleton>
        <ErrorState message={t("auth.unavailable")} onRetry={retry} />
      </ShellSkeleton>
    );
  }
  return <ShellSkeleton />;
}
