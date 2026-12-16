import { describe, expect, it, vi, beforeEach } from "vitest";
import { apiFetch, ApiError } from "@/lib/api-client";
import * as auth from "@/lib/auth";

vi.mock("@/lib/auth", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/auth")>()),
  getAccessToken: vi.fn(),
  refreshAccessToken: vi.fn(),
  clearTokens: vi.fn(),
}));

describe("apiFetch", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
    vi.mocked(auth.getAccessToken).mockReturnValue("access-token-1");
  });

  it("attaches the Authorization header and returns parsed JSON", async () => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response(JSON.stringify({ ok: true }), { status: 200 }));

    const result = await apiFetch<{ ok: boolean }>("/api/v1/player/profile");

    expect(result).toEqual({ ok: true });
    const [, init] = vi.mocked(fetch).mock.calls[0];
    expect((init?.headers as Record<string, string>).Authorization).toBe("Bearer access-token-1");
  });

  it("refreshes and retries once on a 401, then succeeds with the new token", async () => {
    vi.mocked(fetch)
      .mockResolvedValueOnce(new Response("", { status: 401 }))
      .mockResolvedValueOnce(new Response(JSON.stringify({ ok: true }), { status: 200 }));
    vi.mocked(auth.refreshAccessToken).mockResolvedValueOnce("access-token-2");

    const result = await apiFetch<{ ok: boolean }>("/api/v1/player/profile");

    expect(result).toEqual({ ok: true });
    expect(fetch).toHaveBeenCalledTimes(2);
    const [, secondInit] = vi.mocked(fetch).mock.calls[1];
    expect((secondInit?.headers as Record<string, string>).Authorization).toBe("Bearer access-token-2");
  });

  it("throws ApiError and clears tokens when the refresh also fails", async () => {
    vi.mocked(fetch).mockResolvedValue(new Response("", { status: 401 }));
    vi.mocked(auth.refreshAccessToken).mockResolvedValueOnce(null);

    await expect(apiFetch("/api/v1/matches")).rejects.toMatchObject(
      new ApiError(401, "GET /api/v1/matches failed with 401"),
    );
    expect(auth.clearTokens).toHaveBeenCalled();
  });

  it("keeps the session and throws a 503 ApiError when the refresh endpoint is unreachable", async () => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response("", { status: 401 }));
    vi.mocked(auth.refreshAccessToken).mockRejectedValueOnce(new auth.AuthError("unavailable", null));
    vi.mocked(auth.clearTokens).mockClear();

    await expect(apiFetch("/api/v1/matches")).rejects.toMatchObject({ status: 503 });
    expect(auth.clearTokens).not.toHaveBeenCalled();
  });

  it("throws ApiError with the status code on a non-2xx, non-401 response", async () => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response("", { status: 404 }));

    await expect(apiFetch("/api/v1/matches/does-not-exist")).rejects.toMatchObject(
      new ApiError(404, "GET /api/v1/matches/does-not-exist failed with 404"),
    );
  });
});
