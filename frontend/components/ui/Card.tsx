import type { HTMLAttributes } from "react";

interface CardProps extends HTMLAttributes<HTMLElement> {
  as?: "div" | "section" | "article";
  padded?: boolean;
}

export function Card({ as: Tag = "div", padded = true, className = "", ...rest }: CardProps) {
  return <Tag className={`rounded-lg border border-line bg-raised ${padded ? "p-4" : ""} ${className}`} {...rest} />;
}
