import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { usePathname } from "next/navigation";
import { renderWithLocale } from "@/components/ui/test-utils";
import { NavLinks } from "./NavLinks";
import { isNavItemActive } from "./navigation";

vi.mock("next/navigation", () => ({ usePathname: vi.fn() }));

describe("isNavItemActive", () => {
  it("matches / only exactly and other items on their sub-routes too", () => {
    expect(isNavItemActive("/", "/")).toBe(true);
    expect(isNavItemActive("/", "/matches")).toBe(false);
    expect(isNavItemActive("/matches", "/matches")).toBe(true);
    expect(isNavItemActive("/matches", "/matches/abc")).toBe(true);
    expect(isNavItemActive("/matches", "/matchesx")).toBe(false);
  });
});

describe("NavLinks", () => {
  beforeEach(() => vi.mocked(usePathname).mockReset());

  it.each([
    ["/", "Your focus"],
    ["/matches", "Matches"],
    ["/matches/44444444-4444-4444-4444-444444444444", "Matches"],
    ["/patterns", "Patterns"],
    ["/champions", "Champions"],
  ])("marks exactly one item as the current page on %s", (pathname, label) => {
    vi.mocked(usePathname).mockReturnValue(pathname);
    renderWithLocale(<NavLinks variant="sidebar" />);

    const current = screen.getAllByRole("link").filter((link) => link.getAttribute("aria-current") === "page");
    expect(current).toHaveLength(1);
    expect(current[0]).toHaveAccessibleName(label);
  });

  it("links every destination, in both variants", () => {
    vi.mocked(usePathname).mockReturnValue("/");
    const { container } = renderWithLocale(<NavLinks variant="tabbar" />);

    const hrefs = within(container).getAllByRole("link").map((link) => link.getAttribute("href"));
    expect(hrefs).toEqual(["/", "/matches", "/patterns", "/champions"]);
  });
});
