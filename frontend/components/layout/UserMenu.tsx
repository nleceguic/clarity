"use client";

import Link from "next/link";
import { useSyncExternalStore } from "react";
import useSWR from "swr";
import { api } from "@/lib/api-client";
import { getDisplayName, logout } from "@/lib/auth";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { Button } from "@/components/ui/Button";
import { ThemeToggle } from "@/components/ui/ThemeToggle";
import { FOCUS_RING } from "@/components/ui/focus";
import { LocaleToggle } from "./LocaleToggle";

function subscribeStorage(onChange: () => void): () => void {
  window.addEventListener("storage", onChange);
  return () => window.removeEventListener("storage", onChange);
}

export function UserMenu() {
  const { t } = useLocale();
  const displayName = useSyncExternalStore(subscribeStorage, getDisplayName, () => null);
  // Same key as the focus page, so linking or syncing there updates this too.
  const accounts = useSWR("accounts", api.getAccounts);
  const account = accounts.data?.[0];

  async function handleLogout() {
    await logout();
    // A full navigation drops every cached response of the session that just ended.
    // eslint-disable-next-line @next/next/no-location-assign-relative-destination
    window.location.assign("/login");
  }

  return (
    <div className="flex flex-col gap-3">
      <div className="min-w-0">
        {displayName && <p className="truncate text-sm font-medium text-fg">{displayName}</p>}
        {account ? (
          <p className="truncate text-xs text-fg-secondary">
            {account.riotGameName}#{account.riotTagLine}
          </p>
        ) : (
          accounts.data && (
            <Link href="/" className={`text-xs text-accent-fg underline-offset-2 hover:underline ${FOCUS_RING}`}>
              {t("nav.linkAccount")}
            </Link>
          )
        )}
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <LocaleToggle />
        <ThemeToggle />
      </div>
      <Button variant="ghost" size="sm" className="-ml-3 self-start" onClick={() => void handleLogout()}>
        {t("nav.logout")}
      </Button>
    </div>
  );
}
