import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ChampionBucketSection } from "./ChampionBucketSection";
import type { ChampionRecommendationResponse } from "@/lib/api-client";
import { LocaleProvider } from "@/lib/i18n/LocaleContext";

const recommendation: ChampionRecommendationResponse = {
  championId: 64,
  championName: "Lee Sin",
  bucket: "BestFit",
  fitScore: 0.82,
  fitScoreConfidence: 1,
  metaStrengthScore: 0.6,
  metaStrengthScoreConfidence: 1,
  reason: "Aggressive early-game skirmishing matches your tracked style profile.",
  generatedAtUtc: "2026-08-20T00:00:00Z",
};

describe("ChampionBucketSection", () => {
  it("renders every recommendation's champion name and why/what-to-improve prose", () => {
    render(
      <LocaleProvider>
        <ChampionBucketSection bucket="BestFit" label="BEST FIT" description="Test description" recommendations={[recommendation]} />
      </LocaleProvider>,
    );
    expect(screen.getByText("BEST FIT")).toBeInTheDocument();
    expect(screen.getByText("Test description")).toBeInTheDocument();
    expect(screen.getByText("Lee Sin")).toBeInTheDocument();
    expect(screen.getByText(/Aggressive early-game skirmishing/)).toBeInTheDocument();
  });

  it("renders an explicit empty state instead of an empty section", () => {
    render(
      <LocaleProvider>
        <ChampionBucketSection bucket="Avoid" label="AVOID" description="Test description" recommendations={[]} />
      </LocaleProvider>,
    );
    expect(screen.getByText("AVOID")).toBeInTheDocument();
    expect(screen.getByText(/No recommendations in this bucket yet/)).toBeInTheDocument();
  });
});
