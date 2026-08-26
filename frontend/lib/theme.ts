// frontend/lib/theme.ts
// Brand palette (Project Spec §3) for contexts that can't use a Tailwind class directly
// (inline SVG/canvas timeline drawing, dynamic style objects). Tailwind utilities
// (bg-navy, text-accent-blue, etc.) are the default for everything else.
export const BRAND_COLORS = {
  navy: "#0B1F3A",
  primaryBlue: "#123A6B",
  accentBlue: "#4A7FC7",
  surface: "#FFFFFF",
  surfaceMuted: "#F4F6F9",
  severityHigh: "#B3261E",
  severityMedium: "#B26A1E",
  severityLow: "#1E7A4C",
} as const;
