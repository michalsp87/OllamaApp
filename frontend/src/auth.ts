// Keeps the Google ID token for the current browser tab and notifies React when it changes.

const STORAGE_KEY = "ollamaapp.idToken";

export interface AuthUser {
  email: string;
  name?: string;
  picture?: string;
  /** Expiry as a Unix timestamp (seconds). Google ID tokens live ~1 hour. */
  exp: number;
}

let token: string | null = readStored();
const listeners = new Set<() => void>();

function readStored(): string | null {
  try {
    return sessionStorage.getItem(STORAGE_KEY);
  } catch {
    return null;
  }
}

function store(value: string | null) {
  try {
    if (value) sessionStorage.setItem(STORAGE_KEY, value);
    else sessionStorage.removeItem(STORAGE_KEY);
  } catch {
    // Storage unavailable (e.g. privacy mode) — the token still lives in memory.
  }
}

/** Reads the JWT payload (no signature check — that is the backend's job). */
export function decodeUser(jwt: string): AuthUser | null {
  try {
    const payload = jwt.split(".")[1].replace(/-/g, "+").replace(/_/g, "/");
    const bytes = Uint8Array.from(atob(payload), (c) => c.charCodeAt(0));
    return JSON.parse(new TextDecoder().decode(bytes)) as AuthUser;
  } catch {
    return null;
  }
}

function isFresh(jwt: string): boolean {
  const user = decodeUser(jwt);
  return !!user && user.exp * 1000 > Date.now() + 30_000;
}

function notify() {
  listeners.forEach((fn) => fn());
}

export const auth = {
  /** Current token, or null when missing/expired. */
  token(): string | null {
    return token && isFresh(token) ? token : null;
  },
  user(): AuthUser | null {
    const t = auth.token();
    return t ? decodeUser(t) : null;
  },
  signIn(idToken: string) {
    token = idToken;
    store(idToken);
    notify();
  },
  signOut() {
    token = null;
    store(null);
    window.google?.accounts.id.disableAutoSelect();
    notify();
  },
  subscribe(fn: () => void): () => void {
    listeners.add(fn);
    return () => {
      listeners.delete(fn);
    };
  },
};
