export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAtUtc: string;
  playerId: string;
  displayName: string;
}

const ACCESS_TOKEN_KEY = "clarity.accessToken";
const REFRESH_TOKEN_KEY = "clarity.refreshToken";

export function getAccessToken(): string | null {
  if (typeof window === "undefined") return null;
  return window.localStorage.getItem(ACCESS_TOKEN_KEY);
}

export function getRefreshToken(): string | null {
  if (typeof window === "undefined") return null;
  return window.localStorage.getItem(REFRESH_TOKEN_KEY);
}

export function setTokens(accessToken: string, refreshToken: string): void {
  window.localStorage.setItem(ACCESS_TOKEN_KEY, accessToken);
  window.localStorage.setItem(REFRESH_TOKEN_KEY, refreshToken);
}

export function clearTokens(): void {
  window.localStorage.removeItem(ACCESS_TOKEN_KEY);
  window.localStorage.removeItem(REFRESH_TOKEN_KEY);
}

async function postJson<T>(path: string, body: unknown): Promise<T> {
  const response = await fetch(path, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
  if (!response.ok) {
    throw new Error(`${path} failed with ${response.status}`);
  }
  return (await response.json()) as T;
}

export async function register(displayName: string, email: string, password: string): Promise<AuthResponse> {
  const result = await postJson<AuthResponse>("/api/v1/auth/register", { displayName, email, password });
  setTokens(result.accessToken, result.refreshToken);
  return result;
}

export async function login(email: string, password: string): Promise<AuthResponse> {
  const result = await postJson<AuthResponse>("/api/v1/auth/login", { email, password });
  setTokens(result.accessToken, result.refreshToken);
  return result;
}

/** Returns the new access token, or null if the refresh token is missing/invalid — callers must then send the user to /login. */
export async function refreshAccessToken(): Promise<string | null> {
  const refreshToken = getRefreshToken();
  if (!refreshToken) return null;

  try {
    const result = await postJson<AuthResponse>("/api/v1/auth/refresh", { refreshToken });
    setTokens(result.accessToken, result.refreshToken);
    return result.accessToken;
  } catch {
    clearTokens();
    return null;
  }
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
