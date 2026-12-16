"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { FOCUS_RING } from "@/components/ui/focus";
import { useLocale } from "@/lib/i18n/LocaleContext";
import { NAV_ITEMS, isNavItemActive } from "./navigation";

const VARIANTS = {
  sidebar: {
    list: "flex flex-col gap-1",
    link: "flex items-center gap-3 rounded-md px-3 py-2 text-sm font-medium",
    active: "bg-accent/10 text-fg",
    idle: "text-fg-secondary hover:bg-accent/5 hover:text-fg",
  },
  tabbar: {
    list: "grid grid-cols-4",
    link: "flex flex-col items-center gap-1 px-1 py-2 text-[11px] font-medium",
    active: "text-accent-fg",
    idle: "text-fg-muted hover:text-fg",
  },
} as const;

export function NavLinks({ variant }: { variant: keyof typeof VARIANTS }) {
  const pathname = usePathname();
  const { t } = useLocale();
  const styles = VARIANTS[variant];

  return (
    <ul className={styles.list}>
      {NAV_ITEMS.map((item) => {
        const active = isNavItemActive(item.href, pathname);
        return (
          <li key={item.href}>
            <Link
              href={item.href}
              aria-current={active ? "page" : undefined}
              className={`${styles.link} ${active ? styles.active : styles.idle} transition-colors ${FOCUS_RING}`}
            >
              {item.icon}
              <span>{t(item.labelKey)}</span>
            </Link>
          </li>
        );
      })}
    </ul>
  );
}
