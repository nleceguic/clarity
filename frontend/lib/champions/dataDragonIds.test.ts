import { describe, expect, it } from "vitest";
import { championPortraitUrl, DATA_DRAGON_PATCH_VERSION } from "./dataDragonIds";

describe("championPortraitUrl", () => {
  it("returns the Data Dragon CDN URL for a known championId", () => {
    expect(championPortraitUrl(64)).toBe(
      `https://ddragon.leagueoflegends.com/cdn/${DATA_DRAGON_PATCH_VERSION}/img/champion/LeeSin.png`,
    );
  });

  it("returns null for an unmapped championId", () => {
    expect(championPortraitUrl(999999)).toBeNull();
  });

  it("maps champions whose display name doesn't match their Data Dragon id by simple formula", () => {
    // Cho'Gath -> Chogath (not "Cho'Gath" or "ChoGath")
    expect(championPortraitUrl(31)).toBe(
      `https://ddragon.leagueoflegends.com/cdn/${DATA_DRAGON_PATCH_VERSION}/img/champion/Chogath.png`,
    );
    // Wukong -> MonkeyKing (completely different id, not derivable from the display name at all)
    expect(championPortraitUrl(62)).toBe(
      `https://ddragon.leagueoflegends.com/cdn/${DATA_DRAGON_PATCH_VERSION}/img/champion/MonkeyKing.png`,
    );
  });
});
