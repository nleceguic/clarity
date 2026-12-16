// Design tokens for contexts that can't use a Tailwind class (inline SVG, canvas, dynamic style
// objects). The values live only in app/globals.css; this module names them and reads them back,
// so a theme switch or a palette change never needs a second edit here. cssVar() resolves at the
// element it styles, so it also follows a data-theme set on a subtree.
import type { DecisionQualityLevel } from "@/lib/api-client";

export const TOKENS = {
  canvas: "--ds-canvas",
  raised: "--ds-raised",
  overlay: "--ds-overlay",
  line: "--ds-line",
  lineStrong: "--ds-line-strong",
  fg: "--ds-fg",
  fgSecondary: "--ds-fg-secondary",
  fgMuted: "--ds-fg-muted",
  accent: "--ds-accent",
  accentHover: "--ds-accent-hover",
  onAccent: "--ds-on-accent",
  accentFg: "--ds-accent-fg",
  focus: "--ds-focus",
  success: "--ds-success",
  warning: "--ds-warning",
  danger: "--ds-danger",
  info: "--ds-info",
  confidenceHigh: "--ds-confidence-high",
  confidenceMedium: "--ds-confidence-medium",
  confidenceLow: "--ds-confidence-low",
  qualityExcellent: "--ds-quality-excellent",
  onQualityExcellent: "--ds-on-quality-excellent",
  qualityGood: "--ds-quality-good",
  onQualityGood: "--ds-on-quality-good",
  qualityNeutral: "--ds-quality-neutral",
  onQualityNeutral: "--ds-on-quality-neutral",
  qualityQuestionable: "--ds-quality-questionable",
  onQualityQuestionable: "--ds-on-quality-questionable",
  qualityBad: "--ds-quality-bad",
  onQualityBad: "--ds-on-quality-bad",
  qualityCritical: "--ds-quality-critical",
  onQualityCritical: "--ds-on-quality-critical",
  win: "--ds-win",
  onWin: "--ds-on-win",
  loss: "--ds-loss",
  onLoss: "--ds-on-loss",
} as const;

export type TokenName = keyof typeof TOKENS;

/** A CSS value for style props and SVG fill/stroke: follows the active theme with no re-render. */
export function cssVar(name: TokenName): string {
  return `var(${TOKENS[name]})`;
}

/** The resolved color, for canvas drawing. Re-read it after a theme change. */
export function resolveToken(name: TokenName, element: Element = document.documentElement): string {
  return getComputedStyle(element).getPropertyValue(TOKENS[name]).trim();
}

export const QUALITY_TOKENS: Record<DecisionQualityLevel, { fill: TokenName; fg: TokenName }> = {
  Excellent: { fill: "qualityExcellent", fg: "onQualityExcellent" },
  Good: { fill: "qualityGood", fg: "onQualityGood" },
  Neutral: { fill: "qualityNeutral", fg: "onQualityNeutral" },
  Questionable: { fill: "qualityQuestionable", fg: "onQualityQuestionable" },
  Bad: { fill: "qualityBad", fg: "onQualityBad" },
  Critical: { fill: "qualityCritical", fg: "onQualityCritical" },
};
