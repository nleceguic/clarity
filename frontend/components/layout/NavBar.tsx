"use client";

import Link from "next/link";
import { useLocale } from "@/lib/i18n/LocaleContext";
import type { TranslationKey } from "@/lib/i18n/translations";
import { ThemeToggle } from "@/components/ui/ThemeToggle";

const LINKS: { href: string; key: TranslationKey }[] = [
  { href: "/dashboard", key: "nav.dashboard" },
  { href: "/champions", key: "nav.champions" },
  { href: "/training", key: "nav.training" },
];

export function NavBar() {
  const { locale, setLocale, t } = useLocale();

  return (
    <nav className="bg-navy text-white">
      <div className="mx-auto flex max-w-5xl items-center gap-6 px-6 py-4">
        <span className="font-semibold tracking-tight">Clarity</span>
        {LINKS.map((link) => (
          <Link key={link.href} href={link.href} className="text-sm text-white/80 hover:text-white">
            {t(link.key)}
          </Link>
        ))}
        <ThemeToggle className="ml-auto" />
        <div className="flex items-center rounded-full border border-white/20 text-xs">
          {(["en", "es"] as const).map((option) => (
            <button
              key={option}
              type="button"
              onClick={() => setLocale(option)}
              aria-pressed={locale === option}
              className={`rounded-full px-2.5 py-1 uppercase transition-colors ${
                locale === option ? "bg-white text-navy" : "text-white/70 hover:text-white"
              }`}
            >
              {option}
            </button>
          ))}
        </div>
      </div>
    </nav>
  );
}
