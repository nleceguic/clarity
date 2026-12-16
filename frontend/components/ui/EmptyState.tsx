import type { ReactNode } from "react";

interface EmptyStateProps {
  title: string;
  body?: string;
  action?: ReactNode;
}

export function EmptyState({ title, body, action }: EmptyStateProps) {
  return (
    <div className="flex flex-col items-center gap-2 rounded-lg border border-dashed border-line-strong px-6 py-10 text-center">
      <p className="text-sm font-medium text-fg">{title}</p>
      {body && <p className="max-w-md text-sm text-fg-secondary">{body}</p>}
      {action && <div className="mt-2">{action}</div>}
    </div>
  );
}
