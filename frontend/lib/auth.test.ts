import { describe, expect, it, vi, beforeEach, afterEach } from "vitest";
import { getAccessToken, getRefreshToken, setTokens, clearTokens, login, refreshAccessToken } from "@/lib/auth";

describe("token storage", () => {
  afterEach(() => window.localStorage.clear());

  it("round-trips access/refresh tokens through localStorage", () => {
    setTokens("access-1", "refresh-1");

    expect(getAccessToken()).toBe("access-1");
    expect(getRefreshToken()).toBe("refresh-1");

    clearTokens();

    expect(getAccessToken()).toBeNull();
    expect(getRefreshToken()).toBeNull();
  });
});

describe("login", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
    window.localStorage.clear();
  });

  it("posts credentials and persists the returned tokens", async () => {
    const body = {
      accessToken: "access-1",
      refreshToken: "refresh-1",
      accessTokenExpiresAtUtc: "2026-08-27T00:15:00Z",
      playerId: "11111111-1111-1111-1111-111111111111",
      displayName: "Test Player",
    };
    vi.mocked(fetch).mockResolvedValueOnce(new Response(JSON.stringify(body), { status: 200 }));

    const result = await login("player@test.clarity.dev", "correct-horse-battery-staple");

    expect(result).toEqual(body);
    expect(getAccessToken()).toBe("access-1");
    const [path, init] = vi.mocked(fetch).mock.calls[0];
    expect(path).toBe("/api/v1/auth/login");
    expect(JSON.parse(init!.body as string)).toEqual({ email: "player@test.clarity.dev", password: "correct-horse-battery-staple" });
  });
});

describe("refreshAccessToken", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
    window.localStorage.clear();
  });

  it("returns null and clears tokens when there is no refresh token stored", async () => {
    const result = await refreshAccessToken();

    expect(result).toBeNull();
    expect(fetch).not.toHaveBeenCalled();
  });

  it("clears tokens and returns null when the server rejects the refresh token", async () => {
    setTokens("stale-access", "stale-refresh");
    vi.mocked(fetch).mockResolvedValueOnce(new Response("", { status: 401 }));

    const result = await refreshAccessToken();

    expect(result).toBeNull();
    expect(getAccessToken()).toBeNull();
  });
});
