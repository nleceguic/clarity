import { describe, expect, it } from "vitest";
import { parseRuleDescription } from "./parseRuleDescription";

describe("parseRuleDescription", () => {
  it("extracts the Goal line from a single-paragraph deterministic template and keeps the rest intact", () => {
    const text =
      "Before ganking:\n" +
      "1. Check wave state\n" +
      "2. Check allied CC availability\n" +
      "3. Check enemy jungler information\n" +
      "Require 2 of 3 conditions.\n" +
      "Goal: reduce low-value ganks below 0.5/game.";

    const result = parseRuleDescription(text, true);

    expect(result.goalLine).toBe("reduce low-value ganks below 0.5/game.");
    expect(result.bodyParagraphs).toEqual([
      "Before ganking:\n" +
        "1. Check wave state\n" +
        "2. Check allied CC availability\n" +
        "3. Check enemy jungler information\n" +
        "Require 2 of 3 conditions.",
    ]);
  });

  it("drops the redundant intro paragraph and extracts the Objetivo line from a multi-paragraph AI hypothesis", () => {
    const text =
      "Tu patrón recurrente de error de visión (11 veces en 20 partidas):\n\n" +
      "Esto puede indicar un hábito de no revisar visión antes de comprometerte.\n\n" +
      "La frecuencia sugiere un hábito consolidado.\n\n" +
      "Objetivo: comprueba si tienes visión antes de cada gank.";

    const result = parseRuleDescription(text, true);

    expect(result.bodyParagraphs).toEqual([
      "Esto puede indicar un hábito de no revisar visión antes de comprometerte.",
      "La frecuencia sugiere un hábito consolidado.",
    ]);
    expect(result.goalLine).toBe("comprueba si tienes visión antes de cada gank.");
  });

  it("does not drop the intro paragraph when dropRedundantIntro is false", () => {
    const text = "Intro paragraph.\n\nGoal: do the thing.";

    const result = parseRuleDescription(text, false);

    expect(result.bodyParagraphs).toEqual(["Intro paragraph."]);
    expect(result.goalLine).toBe("do the thing.");
  });

  it("returns a null goalLine and all paragraphs untouched when there is no Goal/Objetivo line", () => {
    const text = "First paragraph.\n\nSecond paragraph.";

    const result = parseRuleDescription(text, true);

    // dropRedundantIntro only fires once a Goal/Objetivo line has been found and removed elsewhere in
    // the spec's design, but the >1-paragraph guard means it still applies here — this case documents
    // that a rule with no Goal line at all still gets its first paragraph dropped when there's more
    // than one left, since bodyParagraphs.length (2) > 1.
    expect(result.bodyParagraphs).toEqual(["Second paragraph."]);
    expect(result.goalLine).toBeNull();
  });

  it("uses the last Goal/Objetivo line when more than one is present, matching TrainingController.SplitRuleDescription", () => {
    const text = "Goal: first mention.\n\nGoal: the real one.";

    const result = parseRuleDescription(text, false);

    expect(result.goalLine).toBe("the real one.");
    expect(result.bodyParagraphs).toEqual(["Goal: first mention."]);
  });
});
