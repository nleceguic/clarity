"use client";

import { cloneElement, useEffect, useId, useState, type FocusEvent, type ReactElement } from "react";

interface TriggerProps {
  "aria-describedby"?: string;
  onFocus?: (event: FocusEvent) => void;
  onBlur?: (event: FocusEvent) => void;
}

interface TooltipProps {
  content: string;
  /** A single focusable element (button, link, or an element with tabIndex={0}). */
  children: ReactElement<TriggerProps>;
  side?: "top" | "bottom";
}

export function Tooltip({ content, children, side = "top" }: TooltipProps) {
  const id = useId();
  const [open, setOpen] = useState(false);
  const childProps = children.props;

  // Escape dismisses the tooltip whether it opened from hover or focus (WCAG 1.4.13).
  useEffect(() => {
    if (!open) return;
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") setOpen(false);
    };
    document.addEventListener("keydown", onKeyDown);
    return () => document.removeEventListener("keydown", onKeyDown);
  }, [open]);

  const trigger = cloneElement(children, {
    "aria-describedby": [childProps["aria-describedby"], id].filter(Boolean).join(" "),
    onFocus: (event: FocusEvent) => {
      childProps.onFocus?.(event);
      setOpen(true);
    },
    onBlur: (event: FocusEvent) => {
      childProps.onBlur?.(event);
      setOpen(false);
    },
  });

  return (
    <span className="relative inline-flex" onMouseEnter={() => setOpen(true)} onMouseLeave={() => setOpen(false)}>
      {trigger}
      <span
        role="tooltip"
        id={id}
        hidden={!open}
        className={`pointer-events-none absolute left-0 z-20 w-max max-w-64 rounded-md border border-line-strong bg-overlay px-2.5 py-1.5 text-xs text-fg shadow-lg ${
          side === "top" ? "bottom-full mb-2" : "top-full mt-2"
        }`}
      >
        {content}
      </span>
    </span>
  );
}
