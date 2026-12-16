"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useId, useState, type ReactNode } from "react";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { FOCUS_RING } from "@/components/ui/focus";
import { NavLinks } from "./NavLinks";
import { UserMenu } from "./UserMenu";

export const MAIN_CONTENT_ID = "main-content";

function Brand() {
  return (
    <Link href="/" className={`rounded-md text-lg font-semibold tracking-tight text-fg ${FOCUS_RING}`}>
      Clarity
    </Link>
  );
}

/** Desktop (md and up): left sidebar with the user menu at its foot. Mobile: top bar with an account panel and a bottom tab bar. */
export function AppShell({ children }: { children: ReactNode }) {
  const { t } = useLocale();
  const pathname = usePathname();
  const panelId = useId();
  const [accountOpen, setAccountOpen] = useState(false);
  const [openedAt, setOpenedAt] = useState(pathname);

  // Navigating closes the mobile account panel (state adjusted during render, not in an effect).
  if (openedAt !== pathname) {
    setOpenedAt(pathname);
    setAccountOpen(false);
  }

  useEffect(() => {
    if (!accountOpen) return;
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") setAccountOpen(false);
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [accountOpen]);

  return (
    <div className="min-h-screen md:flex">
      <a
        href={`#${MAIN_CONTENT_ID}`}
        className="sr-only z-50 rounded-md bg-raised px-3 py-2 text-sm text-fg focus:not-sr-only focus:fixed focus:left-3 focus:top-3"
      >
        {t("nav.skipToContent")}
      </a>

      <aside className="hidden w-60 shrink-0 flex-col border-r border-line bg-raised md:sticky md:top-0 md:flex md:h-screen">
        <div className="px-5 py-5">
          <Brand />
        </div>
        <nav aria-label={t("nav.primary")} className="flex-1 px-3">
          <NavLinks variant="sidebar" />
        </nav>
        <div className="border-t border-line px-4 py-4">
          <UserMenu />
        </div>
      </aside>

      <header className="sticky top-0 z-30 border-b border-line bg-raised md:hidden">
        <div className="flex items-center justify-between px-4 py-3">
          <Brand />
          <button
            type="button"
            aria-expanded={accountOpen}
            aria-controls={panelId}
            onClick={() => setAccountOpen((open) => !open)}
            className={`rounded-md border border-line-strong px-3 py-1.5 text-xs font-medium text-fg-secondary hover:text-fg ${FOCUS_RING}`}
          >
            {t("nav.account")}
          </button>
        </div>
        {accountOpen && (
          <div id={panelId} className="border-t border-line px-4 py-4">
            <UserMenu />
          </div>
        )}
      </header>

      <main id={MAIN_CONTENT_ID} tabIndex={-1} className="min-w-0 flex-1 px-4 pb-24 pt-6 outline-none md:px-8 md:pb-10 md:pt-8">
        <div className="mx-auto max-w-5xl">{children}</div>
      </main>

      <nav
        aria-label={t("nav.primary")}
        className="fixed inset-x-0 bottom-0 z-30 border-t border-line bg-raised pb-[env(safe-area-inset-bottom)] md:hidden"
      >
        <NavLinks variant="tabbar" />
      </nav>
    </div>
  );
}
