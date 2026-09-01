"use client";

import type { ReactElement } from "react";
import { useLocale } from "@/lib/i18n/LocaleContext";

interface StatCardProps {
  label: string;
  value: string | null;
  unavailableReason?: string;
  icon?: ReactElement;
}

export function StatCard({ label, value, unavailableReason, icon }: StatCardProps) {
  const { locale } = useLocale();
  return (
    <div className="rounded-lg border border-primary-blue/10 bg-surface p-4 shadow-sm">
      <div className="flex items-center gap-2 text-sm text-primary-blue/70">
        {icon}
        {label}
      </div>
      {value !== null ? (
        <div className="mt-1 text-2xl font-semibold text-navy tabular-nums">{value}</div>
      ) : (
        <div className="mt-1 text-sm text-primary-blue/50">
          {unavailableReason ?? (locale === "es" ? "No disponible" : "Not available")}
        </div>
      )}
    </div>
  );
}
