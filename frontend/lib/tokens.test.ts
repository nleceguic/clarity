import { readFileSync } from "node:fs";
import path from "node:path";
import { describe, expect, it } from "vitest";
import { contrastRatio } from "./contrast";
import { TOKENS } from "./theme";

const css = readFileSync(path.resolve(__dirname, "../app/globals.css"), "utf8");

function declarations(block: string): Record<string, string> {
  const result: Record<string, string> = {};
  for (const [, name, value] of block.matchAll(/(--ds-[\w-]+):\s*(#[0-9a-fA-F]{6})\s*;/g)) {
    result[name] = value;
  }
  return result;
}

function blockAfter(selector: string): string {
  const start = css.indexOf(selector);
  if (start < 0) throw new Error(`${selector} not found in globals.css`);
  const open = css.indexOf("{", start);
  return css.slice(open + 1, css.indexOf("}", open));
}

const fixed = declarations(blockAfter(":root {"));
const dark = { ...declarations(blockAfter(':root,\n[data-theme="dark"]')), ...fixed };
const lightOverrides = declarations(blockAfter('[data-theme="light"] {'));
const light = { ...fixed, ...lightOverrides };
const themes = { dark, light } as const;

const SURFACES = ["canvas", "raised", "overlay"];
const TEXT_ON_SURFACES = [
  "fg",
  "fg-secondary",
  "fg-muted",
  "accent-fg",
  "success",
  "warning",
  "danger",
  "info",
  "confidence-high",
  "confidence-medium",
  "confidence-low",
];
const FIXED_FILLS = [
  "quality-excellent",
  "quality-good",
  "quality-neutral",
  "quality-questionable",
  "quality-bad",
  "quality-critical",
  "win",
  "loss",
];

type Pair = { theme: keyof typeof themes; fg: string; bg: string; min: number };

const pairs: Pair[] = [];
for (const theme of ["dark", "light"] as const) {
  for (const bg of SURFACES) {
    for (const fg of TEXT_ON_SURFACES) pairs.push({ theme, fg, bg, min: 4.5 });
    pairs.push({ theme, fg: "focus", bg, min: 3 });
  }
  pairs.push({ theme, fg: "on-accent", bg: "accent", min: 4.5 });
  pairs.push({ theme, fg: "on-accent", bg: "accent-hover", min: 4.5 });
}
for (const fill of FIXED_FILLS) {
  pairs.push({ theme: "dark", fg: `on-${fill}`, bg: fill, min: 4.5 });
  for (const bg of ["canvas", "raised"]) pairs.push({ theme: "dark", fg: fill, bg, min: 3 });
}

describe("design tokens", () => {
  it("defines every token lib/theme.ts names", () => {
    for (const variable of Object.values(TOKENS)) expect(dark).toHaveProperty(variable);
  });

  it("overrides every theme-dependent token in the light theme", () => {
    const themed = Object.keys(dark).filter((name) => !(name in fixed));
    expect(Object.keys(lightOverrides).sort()).toEqual(themed.sort());
  });

  it("keeps quality and result colors identical in both themes", () => {
    for (const fill of FIXED_FILLS) {
      expect(lightOverrides).not.toHaveProperty(`--ds-${fill}`);
      expect(lightOverrides).not.toHaveProperty(`--color-on-${fill}`);
    }
  });

  it.each(
    pairs.map((p) => {
      const ratio = contrastRatio(themes[p.theme][`--ds-${p.fg}`], themes[p.theme][`--ds-${p.bg}`]);
      return { ...p, ratio, label: `${p.theme}: ${p.fg} on ${p.bg} = ${ratio.toFixed(2)}:1 (min ${p.min})` };
    }),
  )("$label", ({ ratio, min }) => {
    expect(ratio).toBeGreaterThanOrEqual(min);
  });
});
