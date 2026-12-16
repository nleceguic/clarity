export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAtUtc: string;
  playerId: string;
  displayName: string;
}

const ACCESS_TOKEN_KEY = "clarity.accessToken";
const REFRESH_TOKEN_KEY = "clarity.refreshToken";
const DISPLAY_NAME_KEY = "clarity.displayName";

/**
 * What went wrong on an auth endpoint, from its status code (AuthController):
 * 401 on login → invalidCredentials, 409 on register → emailTaken, 400 → invalidInput,
 * 429 → rateLimited, 5xx or no response at all → unavailable.
 */
export type AuthErrorKind = "invalidCredentials" | "emailTaken" | "invalidInput" | "rateLimited" | "unavailable";

export class AuthError extends Error {
  constructor(
    public readonly kind: AuthErrorKind,
    public readonly status: number | null,
  ) {
    super(`auth request failed: ${kind}${status === null ? "" : ` (${status})`}`);
    this.name = "AuthError";
  }
}

function kindForStatus(status: number): AuthErrorKind {
  if (status === 401) return "invalidCredentials";
  if (status === 409) return "emailTaken";
  if (status === 429) return "rateLimited";
  if (status >= 500) return "unavailable";
  return "invalidInput";
}

export function getAccessToken(): string | null {
  if (typeof window === "undefined") return null;
  return window.localStorage.getItem(ACCESS_TOKEN_KEY);
}

export function getRefreshToken(): string | null {
  if (typeof window === "undefined") return null;
  return window.localStorage.getItem(REFRESH_TOKEN_KEY);
}

/** The name the API returned at the last login, register or refresh; null before any of them. */
export function getDisplayName(): string | null {
  if (typeof window === "undefined") return null;
  return window.localStorage.getItem(DISPLAY_NAME_KEY);
}

export function setTokens(accessToken: string, refreshToken: string): void {
  window.localStorage.setItem(ACCESS_TOKEN_KEY, accessToken);
  window.localStorage.setItem(REFRESH_TOKEN_KEY, refreshToken);
}

function storeSession(result: AuthResponse): void {
  setTokens(result.accessToken, result.refreshToken);
  window.localStorage.setItem(DISPLAY_NAME_KEY, result.displayName);
}

export function clearTokens(): void {
  window.localStorage.removeItem(ACCESS_TOKEN_KEY);
  window.localStorage.removeItem(REFRESH_TOKEN_KEY);
  window.localStorage.removeItem(DISPLAY_NAME_KEY);
}

async function postJson<T>(path: string, body: unknown): Promise<T> {
  let response: Response;
  try {
    response = await fetch(path, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(body),
    });
  } catch {
    throw new AuthError("unavailable", null);
  }
  if (!response.ok) {
    throw new AuthError(kindForStatus(response.status), response.status);
  }
  return (await response.json()) as T;
}

export async function register(displayName: string, email: string, password: string): Promise<AuthResponse> {
  const result = await postJson<AuthResponse>("/api/v1/auth/register", { displayName, email, password });
  storeSession(result);
  return result;
}

export async function login(email: string, password: string): Promise<AuthResponse> {
  const result = await postJson<AuthResponse>("/api/v1/auth/login", { email, password });
  storeSession(result);
  return result;
}

let pendingRefresh: Promise<string | null> | null = null;

async function doRefresh(): Promise<string | null> {
  const refreshToken = getRefreshToken();
  if (!refreshToken) return null;

  try {
    const result = await postJson<AuthResponse>("/api/v1/auth/refresh", { refreshToken });
    storeSession(result);
    return result.accessToken;
  } catch (error) {
    // An unreachable server says nothing about the session: keep it and let the caller retry.
    if (error instanceof AuthError && error.kind === "unavailable") throw error;
    clearTokens();
    return null;
  }
}

/**
 * Returns the new access token, or null if the refresh token is missing or rejected: callers must
 * then send the user to /login. Throws AuthError("unavailable") when the server cannot be reached.
 * Concurrent callers share one request, because the API rotates refresh tokens on every use.
 */
export function refreshAccessToken(): Promise<string | null> {
  pendingRefresh ??= doRefresh().finally(() => {
    pendingRefresh = null;
  });
  return pendingRefresh;
}

export async function logout(): Promise<void> {
  const refreshToken = getRefreshToken();
  clearTokens();
  if (refreshToken) {
    await fetch("/api/v1/auth/logout", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ refreshToken }),
    }).catch(() => {});
  }
}

/** Only same-origin absolute paths are accepted, so ?next= cannot send the user to another site. */
export function safeReturnPath(candidate: string | null | undefined): string {
  if (!candidate || !candidate.startsWith("/") || candidate.startsWith("//") || candidate.startsWith("/\\")) return "/";
  if (candidate === "/login" || candidate.startsWith("/login?")) return "/";
  return candidate;
}

export function loginUrl(returnTo?: string): string {
  const path = safeReturnPath(returnTo);
  return path === "/" ? "/login" : `/login?next=${encodeURIComponent(path)}`;
}
