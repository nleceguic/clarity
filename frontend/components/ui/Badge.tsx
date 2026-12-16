import type { CSSProperties, ReactNode } from "react";

export type BadgeTone = "neutral" | "accent" | "success" | "warning" | "danger" | "info";

const TONES: Record<BadgeTone, string> = {
  neutral: "border-line-strong text-fg-secondary",
  accent: "border-accent-fg/40 text-accent-fg",
  success: "border-success/40 text-success",
  warning: "border-warning/40 text-warning",
  danger: "border-danger/40 text-danger",
  info: "border-info/40 text-info",
};

interface BadgeProps {
  children: ReactNode;
  tone?: BadgeTone;
  /** A solid fill with its paired text color, for the fixed quality/result tokens. Overrides tone. */
  solid?: { background: string; color: string };
  className?: string;
  title?: string;
}

export function Badge({ children, tone = "neutral", solid, className = "", title }: BadgeProps) {
  const style: CSSProperties | undefined = solid ? { backgroundColor: solid.background, color: solid.color } : undefined;
  return (
    <span
      title={title}
      style={style}
      className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-2 py-0.5 text-xs font-medium ${solid ? "" : `border ${TONES[tone]}`} ${className}`}
    >
      {children}
    </span>
  );
}
