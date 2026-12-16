import { describe, expect, it } from "vitest";
import { confidenceLevel } from "./confidence";

describe("confidenceLevel", () => {
  it.each([
    [1, "high"],
    [0.7, "high"],
    [0.6999, "medium"],
    [0.6, "medium"],
    [0.5999, "low"],
    [0, "low"],
  ] as const)("maps %s to %s", (value, level) => {
    expect(confidenceLevel(value)).toBe(level);
  });
});
