import type { ReactNode } from "react";
import type { TranslationKey } from "@/lib/i18n/translations";

export interface NavItem {
  href: string;
  labelKey: TranslationKey;
  icon: ReactNode;
}

function Icon({ children }: { children: ReactNode }) {
  return (
    <svg
      viewBox="0 0 24 24"
      width="20"
      height="20"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.75"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      {children}
    </svg>
  );
}

export const NAV_ITEMS: NavItem[] = [
  {
    href: "/",
    labelKey: "nav.focus",
    icon: (
      <Icon>
        <circle cx="12" cy="12" r="8" />
        <circle cx="12" cy="12" r="3" />
      </Icon>
    ),
  },
  {
    href: "/matches",
    labelKey: "nav.matches",
    icon: (
      <Icon>
        <path d="M4 6h16M4 12h16M4 18h10" />
      </Icon>
    ),
  },
  {
    href: "/patterns",
    labelKey: "nav.patterns",
    icon: (
      <Icon>
        <path d="M4 17l5-5 4 4 7-8" />
      </Icon>
    ),
  },
  {
    href: "/champions",
    labelKey: "nav.champions",
    icon: (
      <Icon>
        <path d="M12 3l7 4v5c0 4.5-3 7.5-7 9-4-1.5-7-4.5-7-9V7z" />
      </Icon>
    ),
  },
];

/** "/" matches only itself; every other item also owns its sub-routes (/matches/{id} is Matches). */
export function isNavItemActive(href: string, pathname: string): boolean {
  if (href === "/") return pathname === "/";
  return pathname === href || pathname.startsWith(`${href}/`);
}
