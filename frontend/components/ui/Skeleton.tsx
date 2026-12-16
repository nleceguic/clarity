"use client";

import { useLocale } from "@/lib/i18n/LocaleContext";

interface SkeletonProps {
  className?: string;
  /** Lines of placeholder text; ignored when className sets an explicit size. */
  lines?: number;
}

export function Skeleton({ className, lines = 1 }: SkeletonProps) {
  const { t } = useLocale();
  return (
    <div role="status" aria-busy="true" aria-label={t("ui.loading")} className="flex flex-col gap-2">
      {className ? (
        <div className={`animate-pulse rounded-md bg-line motion-reduce:animate-none ${className}`} />
      ) : (
        Array.from({ length: lines }, (_, i) => (
          <div
            key={i}
            className={`h-3 animate-pulse rounded bg-line motion-reduce:animate-none ${i === lines - 1 && lines > 1 ? "w-2/3" : "w-full"}`}
          />
        ))
      )}
    </div>
  );
}
