import { act, fireEvent, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AuthError, setTokens } from "@/lib/auth";
import * as auth from "@/lib/auth";
import { renderWithLocale } from "@/components/ui/test-utils";
import { AuthGuard } from "./AuthGuard";

const replace = vi.fn();
// Next's router object is stable across renders; so is this one.
const router = { replace };
vi.mock("next/navigation", () => ({
  usePathname: () => "/matches/abc",
  useRouter: () => router,
}));

function renderGuard() {
  return renderWithLocale(
    <AuthGuard>
      <p>signed-in content</p>
    </AuthGuard>,
  );
}

describe("AuthGuard", () => {
  beforeEach(() => {
    replace.mockReset();
    window.localStorage.clear();
    window.history.replaceState(null, "", "/matches/abc?tab=decisions");
  });
  afterEach(() => vi.restoreAllMocks());

  it("renders the content once an access token is present", async () => {
    setTokens("access", "refresh");
    renderGuard();

    expect(await screen.findByText("signed-in content")).toBeInTheDocument();
    expect(replace).not.toHaveBeenCalled();
  });

  it("shows the shell skeleton, not a blank screen, while a refresh is pending", async () => {
    window.localStorage.setItem("clarity.refreshToken", "refresh");
    let resolve!: (token: string | null) => void;
    vi.spyOn(auth, "refreshAccessToken").mockReturnValue(new Promise((r) => (resolve = r)));
    renderGuard();

    expect(screen.getByTestId("shell-skeleton")).toBeInTheDocument();
    expect(screen.getAllByRole("status").length).toBeGreaterThan(0);
    expect(screen.queryByText("signed-in content")).not.toBeInTheDocument();

    await act(async () => resolve("new-access"));
    expect(screen.getByText("signed-in content")).toBeInTheDocument();
  });

  it("redirects to /login with the current URL when there is no session", () => {
    renderGuard();

    expect(replace).toHaveBeenCalledWith("/login?next=%2Fmatches%2Fabc%3Ftab%3Ddecisions");
    expect(screen.getByTestId("shell-skeleton")).toBeInTheDocument();
  });

  it("redirects to /login with the current URL when the refresh is rejected", async () => {
    window.localStorage.setItem("clarity.refreshToken", "refresh");
    vi.spyOn(auth, "refreshAccessToken").mockResolvedValue(null);
    renderGuard();

    await vi.waitFor(() => expect(replace).toHaveBeenCalledWith("/login?next=%2Fmatches%2Fabc%3Ftab%3Ddecisions"));
    expect(screen.queryByText("signed-in content")).not.toBeInTheDocument();
  });

  it("keeps the session and offers a retry when the server cannot be reached", async () => {
    window.localStorage.setItem("clarity.refreshToken", "refresh");
    const refresh = vi
      .spyOn(auth, "refreshAccessToken")
      .mockRejectedValueOnce(new AuthError("unavailable", null))
      .mockResolvedValueOnce("new-access");
    renderGuard();

    expect(await screen.findByRole("alert")).toHaveTextContent("not responding");
    expect(replace).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(await screen.findByText("signed-in content")).toBeInTheDocument();
    expect(refresh).toHaveBeenCalledTimes(2);
  });
});
