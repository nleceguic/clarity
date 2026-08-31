export interface ParsedRuleDescription {
  bodyParagraphs: string[];
  goalLine: string | null;
}

const GOAL_PREFIXES = ["Goal:", "Objetivo:"];

/** Splits a prevention-rule description into display-ready body paragraphs plus its trailing
 * "Goal:"/"Objetivo:" line (prefix word stripped), so callers can render that line in its own
 * highlighted callout instead of inline. Mirrors `TrainingController.SplitRuleDescription`'s
 * "last Goal/Objetivo line wins" rule (`src/Clarity.Api/Controllers/TrainingController.cs`) so the
 * two stay in sync.
 *
 * `dropRedundantIntro`, when true, also drops the first paragraph once more than one remains — the
 * deterministic "Tu patrón recurrente de X (Y en Z partidas):" / "Your recurring X pattern (Yx across
 * Z games):" framing line `PreventionRuleGenerator.GenerateFromAiHypothesis` prepends server-side,
 * redundant once a caller renders those same facts structurally (icon + label + frequency chip). The
 * `> 1` guard is what keeps this safe for the three deterministic template rules
 * (WaveStateNeglectRule/ReactiveVisionRule/RoutineResetRule): those are always a single paragraph (only
 * single `\n` line breaks, never a blank line), so this never touches them. */
export function parseRuleDescription(text: string, dropRedundantIntro: boolean): ParsedRuleDescription {
  const paragraphs = text
    .split(/\n{2,}/)
    .map((paragraph) => paragraph.trim())
    .filter((paragraph) => paragraph.length > 0);

  let goalLine: string | null = null;
  let goalParagraphIndex = -1;
  let goalLineIndex = -1;

  paragraphs.forEach((paragraph, paragraphIndex) => {
    paragraph.split("\n").forEach((line, lineIndex) => {
      const prefix = GOAL_PREFIXES.find((candidate) => line.startsWith(candidate));
      if (prefix) {
        goalLine = line.slice(prefix.length).trim();
        goalParagraphIndex = paragraphIndex;
        goalLineIndex = lineIndex;
      }
    });
  });

  let bodyParagraphs = paragraphs.map((paragraph, paragraphIndex) => {
    if (paragraphIndex !== goalParagraphIndex) {
      return paragraph;
    }
    const lines = paragraph.split("\n");
    lines.splice(goalLineIndex, 1);
    return lines.join("\n").trim();
  });

  bodyParagraphs = bodyParagraphs.filter((paragraph) => paragraph.length > 0);

  if (dropRedundantIntro && bodyParagraphs.length > 1) {
    bodyParagraphs = bodyParagraphs.slice(1);
  }

  return { bodyParagraphs, goalLine };
}
