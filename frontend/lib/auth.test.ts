import { describe, expect, it, vi, beforeEach, afterEach } from "vitest";
import {
  AuthError,
  clearTokens,
  getAccessToken,
  getDisplayName,
  getRefreshToken,
  login,
  loginUrl,
  refreshAccessToken,
  register,
  safeReturnPath,
  setTokens,
} from "@/lib/auth";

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
    expect(getDisplayName()).toBe("Test Player");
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

describe("auth errors", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
    window.localStorage.clear();
  });

  it.each([
    [401, "invalidCredentials"],
    [409, "emailTaken"],
    [400, "invalidInput"],
    [429, "rateLimited"],
    [500, "unavailable"],
    [502, "unavailable"],
  ] as const)("maps a %i response to %s", async (status, kind) => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response("", { status }));

    await expect(register("Name", "a@b.dev", "password-1")).rejects.toMatchObject({ kind, status });
  });

  it("maps a network failure to unavailable", async () => {
    vi.mocked(fetch).mockRejectedValueOnce(new TypeError("fetch failed"));

    await expect(login("a@b.dev", "password-1")).rejects.toEqual(new AuthError("unavailable", null));
  });
});

describe("refreshAccessToken concurrency and outages", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
    window.localStorage.clear();
  });

  it("sends a single refresh request for concurrent callers", async () => {
    setTokens("stale-access", "refresh-1");
    const body = {
      accessToken: "access-2",
      refreshToken: "refresh-2",
      accessTokenExpiresAtUtc: "2026-08-27T00:15:00Z",
      playerId: "p",
      displayName: "Test Player",
    };
    vi.mocked(fetch).mockResolvedValueOnce(new Response(JSON.stringify(body), { status: 200 }));

    const [a, b] = await Promise.all([refreshAccessToken(), refreshAccessToken()]);

    expect(a).toBe("access-2");
    expect(b).toBe("access-2");
    expect(fetch).toHaveBeenCalledTimes(1);
    expect(getRefreshToken()).toBe("refresh-2");
  });

  it("keeps the session when the server cannot be reached", async () => {
    setTokens("stale-access", "refresh-1");
    vi.mocked(fetch).mockRejectedValueOnce(new TypeError("fetch failed"));

    await expect(refreshAccessToken()).rejects.toMatchObject({ kind: "unavailable" });
    expect(getRefreshToken()).toBe("refresh-1");
  });
});

describe("return paths", () => {
  it("accepts same-origin paths and falls back to / for anything else", () => {
    expect(safeReturnPath("/matches/1?tab=decisions")).toBe("/matches/1?tab=decisions");
    expect(safeReturnPath(null)).toBe("/");
    expect(safeReturnPath("https://evil.example")).toBe("/");
    expect(safeReturnPath("//evil.example")).toBe("/");
    expect(safeReturnPath("/\\evil.example")).toBe("/");
    expect(safeReturnPath("/login?next=/x")).toBe("/");
  });

  it("builds the login URL with an encoded return path", () => {
    expect(loginUrl("/matches/1")).toBe("/login?next=%2Fmatches%2F1");
    expect(loginUrl("/")).toBe("/login");
  });
});
