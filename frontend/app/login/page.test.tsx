import { fireEvent, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithLocale } from "@/components/ui/test-utils";
import LoginPage from "./page";

const replace = vi.fn();
const router = { replace };
vi.mock("next/navigation", () => ({ useRouter: () => router }));

function fill(label: string, value: string) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
}

describe("LoginPage", () => {
  beforeEach(() => {
    replace.mockReset();
    window.localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    window.history.replaceState(null, "", "/login");
  });

  it("validates fields inline and focuses the first invalid one without calling the API", () => {
    renderWithLocale(<LoginPage />);

    fill("Email", "not-an-email");
    fireEvent.blur(screen.getByLabelText("Email"));
    expect(screen.getByLabelText("Email")).toHaveAttribute("aria-invalid", "true");
    expect(screen.getByLabelText("Email")).toHaveAccessibleDescription(/valid email address/);

    fireEvent.click(screen.getByRole("button", { name: "Log in" }));

    expect(screen.getByLabelText("Password")).toHaveAccessibleDescription("Enter your password.");
    expect(screen.getByLabelText("Email")).toHaveFocus();
    expect(fetch).not.toHaveBeenCalled();
  });

  it("shows a wrong-credentials message from a 401 as an alert", async () => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response("", { status: 401 }));
    renderWithLocale(<LoginPage />);

    fill("Email", "player@test.clarity.dev");
    fill("Password", "wrong-password");
    fireEvent.click(screen.getByRole("button", { name: "Log in" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("don't match an account");
    expect(replace).not.toHaveBeenCalled();
  });

  it("tells the user the email is taken on a 409 from register", async () => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response("", { status: 409 }));
    renderWithLocale(<LoginPage />);

    fireEvent.click(screen.getByRole("button", { name: /Register/ }));
    fill("Display name", "Jungler");
    fill("Email", "player@test.clarity.dev");
    fill("Password", "correct-horse");
    fireEvent.click(screen.getByRole("button", { name: "Create account" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("already registered");
  });

  it("reports the server as unavailable when it cannot be reached", async () => {
    vi.mocked(fetch).mockRejectedValueOnce(new TypeError("fetch failed"));
    renderWithLocale(<LoginPage />);

    fill("Email", "player@test.clarity.dev");
    fill("Password", "whatever-1");
    fireEvent.click(screen.getByRole("button", { name: "Log in" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("not responding");
  });

  it("returns to a same-origin ?next= path after logging in, and ignores other origins", async () => {
    const body = { accessToken: "a", refreshToken: "r", accessTokenExpiresAtUtc: "", playerId: "p", displayName: "Jungler" };
    vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify(body), { status: 200 }));

    window.history.replaceState(null, "", "/login?next=%2Fmatches%2Fabc");
    const { unmount } = renderWithLocale(<LoginPage />);
    fill("Email", "player@test.clarity.dev");
    fill("Password", "correct-horse");
    fireEvent.click(screen.getByRole("button", { name: "Log in" }));
    await vi.waitFor(() => expect(replace).toHaveBeenCalledWith("/matches/abc"));
    unmount();

    window.history.replaceState(null, "", "/login?next=https%3A%2F%2Fevil.example");
    renderWithLocale(<LoginPage />);
    fill("Email", "player@test.clarity.dev");
    fill("Password", "correct-horse");
    fireEvent.click(screen.getByRole("button", { name: "Log in" }));
    await vi.waitFor(() => expect(replace).toHaveBeenLastCalledWith("/"));
  });
});
