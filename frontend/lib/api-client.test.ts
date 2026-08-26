import { describe, expect, it, vi, beforeEach } from "vitest";
import { apiFetch, ApiError, DEV_PLAYER_ID } from "@/lib/api-client";

describe("apiFetch", () => {
  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  it("sends the dev-mode X-Player-Id header and returns parsed JSON", async () => {
    const mockResponse = new Response(JSON.stringify({ ok: true }), { status: 200 });
    vi.mocked(fetch).mockResolvedValueOnce(mockResponse);

    const result = await apiFetch<{ ok: boolean }>("/api/v1/player/profile");

    expect(result).toEqual({ ok: true });
    const [, init] = vi.mocked(fetch).mock.calls[0];
    expect((init?.headers as Record<string, string>)["X-Player-Id"]).toBe(DEV_PLAYER_ID);
  });

  it("throws ApiError with the status code on a non-2xx response", async () => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response("", { status: 404 }));

    await expect(apiFetch("/api/v1/matches/does-not-exist")).rejects.toMatchObject(
      new ApiError(404, "GET /api/v1/matches/does-not-exist failed with 404"),
    );
  });
});
