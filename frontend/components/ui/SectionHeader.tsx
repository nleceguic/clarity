import type { ReactNode } from "react";

interface SectionHeaderProps {
  title: string;
  description?: string;
  action?: ReactNode;
  as?: "h1" | "h2" | "h3";
}

export function SectionHeader({ title, description, action, as: Heading = "h2" }: SectionHeaderProps) {
  const size = Heading === "h1" ? "text-xl" : Heading === "h2" ? "text-base" : "text-sm";
  return (
    <div className="flex items-end justify-between gap-4">
      <div>
        <Heading className={`${size} font-semibold tracking-tight text-fg`}>{title}</Heading>
        {description && <p className="mt-0.5 text-sm text-fg-secondary">{description}</p>}
      </div>
      {action && <div className="shrink-0">{action}</div>}
    </div>
  );
}
