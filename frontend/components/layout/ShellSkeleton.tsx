"use client";

import type { ReactNode } from "react";
import { Skeleton } from "@/components/ui/Skeleton";

/** The shell's outline while the session is checked: same geometry as AppShell, no data, no links. */
export function ShellSkeleton({ children }: { children?: ReactNode }) {
  return (
    <div className="min-h-screen md:flex" data-testid="shell-skeleton">
      <aside aria-hidden="true" className="hidden w-60 shrink-0 flex-col border-r border-line bg-raised md:flex md:h-screen">
        <div className="px-5 py-5 text-lg font-semibold tracking-tight text-fg">Clarity</div>
        <div className="flex flex-col gap-3 px-6 pt-2">
          {Array.from({ length: 4 }, (_, i) => (
            <div key={i} className="h-4 w-32 animate-pulse rounded bg-line motion-reduce:animate-none" />
          ))}
        </div>
      </aside>
      <div aria-hidden="true" className="border-b border-line bg-raised px-4 py-3 text-lg font-semibold tracking-tight text-fg md:hidden">
        Clarity
      </div>
      <main className="min-w-0 flex-1 px-4 pb-24 pt-6 md:px-8 md:pb-10 md:pt-8">
        <div className="mx-auto flex max-w-5xl flex-col gap-4">
          {children ?? (
            <>
              <Skeleton className="h-7 w-48" />
              <Skeleton lines={3} />
            </>
          )}
        </div>
      </main>
      <div aria-hidden="true" className="fixed inset-x-0 bottom-0 h-14 border-t border-line bg-raised md:hidden" />
    </div>
  );
}
