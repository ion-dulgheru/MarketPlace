// Access token-ul sta exclusiv in memorie (nu in localStorage), iar refresh token-ul sta doar
// in cookie-ul HttpOnly openkey_rt setat de API.
const LEGACY_ACCESS_TOKEN_KEY = "openkey_access_token";
const LEGACY_REFRESH_TOKEN_KEY = "openkey_refresh_token";
// Pus la logout (doar un flag boolean fara secrete): previne refacerea automata a sesiunii.
const SIGNED_OUT_KEY = "openkey_signed_out";
const AUTH_CHANNEL_NAME = "openkey_auth";

const isBrowser = typeof window !== "undefined";
const hasLocalStorage = isBrowser && typeof window.localStorage !== "undefined";

let memoryAccessToken: string | null = null;
const listeners = new Set<() => void>();

type AuthSyncMessage = { type: "login" | "logout" };
const authChannel: BroadcastChannel | null =
  isBrowser && typeof BroadcastChannel !== "undefined"
    ? new BroadcastChannel(AUTH_CHANNEL_NAME)
    : null;

function notifyListeners() {
  for (const listener of listeners) {
    listener();
  }
}

function purgeLegacyLocalStorageTokens() {
  if (!hasLocalStorage) return;
  localStorage.removeItem(LEGACY_ACCESS_TOKEN_KEY);
  localStorage.removeItem(LEGACY_REFRESH_TOKEN_KEY);
}

purgeLegacyLocalStorageTokens();

if (authChannel) {
  authChannel.onmessage = (event: MessageEvent<AuthSyncMessage>) => {
    if (event.data?.type === "logout") {
      memoryAccessToken = null;
      notifyListeners();
    } else if (event.data?.type === "login") {
      notifyListeners();
    }
  };
}

if (isBrowser) {
  window.addEventListener("storage", (event) => {
    if (event.key === SIGNED_OUT_KEY && event.newValue !== null) {
      memoryAccessToken = null;
      notifyListeners();
    }
  });
}

export function subscribeAuth(listener: () => void): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

export function saveAccessToken(accessToken: string) {
  memoryAccessToken = accessToken;
  purgeLegacyLocalStorageTokens();
  if (hasLocalStorage) {
    localStorage.removeItem(SIGNED_OUT_KEY);
  }
  notifyListeners();
  authChannel?.postMessage({ type: "login" } satisfies AuthSyncMessage);
}

export function getAccessToken(): string | null {
  return memoryAccessToken;
}

export function clearTokens() {
  memoryAccessToken = null;
  purgeLegacyLocalStorageTokens();
  notifyListeners();
}

export function markSignedOut() {
  memoryAccessToken = null;
  if (hasLocalStorage) {
    localStorage.setItem(SIGNED_OUT_KEY, "1");
  }
  notifyListeners();
  authChannel?.postMessage({ type: "logout" } satisfies AuthSyncMessage);
}

export function isSignedOut(): boolean {
  return hasLocalStorage && localStorage.getItem(SIGNED_OUT_KEY) !== null;
}

export function isLoggedIn(): boolean {
  return memoryAccessToken !== null;
}

function decodeJwtPayload(token: string): Record<string, unknown> | null {
  try {
    const parts = token.split(".");
    const payloadPart = parts[1];
    if (parts.length !== 3 || !payloadPart) return null;
    const base64 = payloadPart.replace(/-/g, "+").replace(/_/g, "/");
    const padded = base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), "=");
    return JSON.parse(atob(padded)) as Record<string, unknown>;
  } catch {
    return null;
  }
}

export function getCurrentUserUuid(): string | null {
  if (!memoryAccessToken) return null;
  const payload = decodeJwtPayload(memoryAccessToken);
  if (!payload) return null;
  return (payload["sub"] ?? payload["nameid"] ?? payload["userId"] ?? null) as string | null;
}

// Extrage rolul utilizatorului logat din JWT access token
export function getUserRole(): string | null {
  if (!memoryAccessToken) return null;
  const payload = decodeJwtPayload(memoryAccessToken);
  if (!payload) return null;
  const role =
    payload["role"] ??
    payload["roles"] ??
    payload["http://schemas.microsoft.com/ws/2008/06/identity/claims/role"] ??
    null;
  if (Array.isArray(role)) {
    return role.includes("Admin") ? "Admin" : ((role[0] as string) ?? null);
  }
  return typeof role === "string" ? role : null;
}

export function hasMfaClaim(): boolean {
  if (!memoryAccessToken) return false;
  const payload = decodeJwtPayload(memoryAccessToken);
  return payload?.["mfa"] === "true";
}

// Returnează true dacă utilizatorul curent are rolul de Admin
export function isAdmin(): boolean {
  return getUserRole() === "Admin";
}
