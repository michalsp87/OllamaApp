import { auth } from "./auth";
import type {
  AuthConfig,
  Conversation,
  ConversationSummary,
  CreateConversationRequest,
  Health,
  Me,
  SendMessageResponse,
} from "./types";

// Locally "/api" goes through the Vite proxy. On Azure the frontend (Static Web Apps)
// calls the API Container App directly: VITE_API_BASE_URL is set at build time.
const BASE = `${(import.meta.env.VITE_API_BASE_URL ?? "").replace(/\/$/, "")}/api`;

/** Adds "Authorization: Bearer <Google ID token>" when the user is signed in. */
function authHeaders(): Record<string, string> {
  const token = auth.token();
  return token ? { Authorization: `Bearer ${token}` } : {};
}

async function readError(res: Response): Promise<string> {
  if (res.status === 401) {
    // Token missing or expired — drop it so the app shows the login screen again.
    auth.signOut();
    return "Sesja wygasła — zaloguj się ponownie.";
  }
  if (res.status === 403) {
    return "To konto Google nie ma dostępu do czatu (dodaj je do Auth:AllowedEmails w backendzie).";
  }
  try {
    const body = await res.json();
    return body.detail ?? body.title ?? res.statusText;
  } catch {
    return res.statusText || `HTTP ${res.status}`;
  }
}

async function http<T>(path: string, init: RequestInit = {}): Promise<T> {
  const res = await fetch(`${BASE}${path}`, {
    ...init,
    headers: { "Content-Type": "application/json", ...authHeaders(), ...init.headers },
  });
  if (!res.ok) throw new Error(await readError(res));
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

const json = (body: unknown): RequestInit => ({ body: JSON.stringify(body) });

export const api = {
  // Auth
  authConfig: () => http<AuthConfig>("/auth/config"),
  me: () => http<Me>("/me"),

  // Status & models
  health: () => http<Health>("/health"),
  models: () => http<string[]>("/models"),

  // Conversations
  listConversations: () => http<ConversationSummary[]>("/conversations"),
  createConversation: (body: CreateConversationRequest = {}) =>
    http<Conversation>("/conversations", { method: "POST", ...json(body) }),
  getConversation: (id: string) => http<Conversation>(`/conversations/${id}`),
  renameConversation: (id: string, title: string) =>
    http<void>(`/conversations/${id}`, { method: "PATCH", ...json({ title }) }),
  deleteConversation: (id: string) =>
    http<void>(`/conversations/${id}`, { method: "DELETE" }),

  // Messages (non-streaming)
  sendMessage: (id: string, content: string) =>
    http<SendMessageResponse>(`/conversations/${id}/messages`, {
      method: "POST",
      ...json({ content }),
    }),

  /**
   * Streaming: the backend sends plain-text chunks as Ollama generates them.
   * `onChunk` is called with each piece of text as it arrives.
   */
  streamMessage: async (id: string, content: string, onChunk: (text: string) => void): Promise<void> => {
    const res = await fetch(`${BASE}/conversations/${id}/messages/stream`, {
      method: "POST",
      headers: { "Content-Type": "application/json", ...authHeaders() },
      body: JSON.stringify({ content }),
    });
    if (!res.ok || !res.body) throw new Error(await readError(res));

    const reader = res.body.getReader();
    const decoder = new TextDecoder();
    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;
      onChunk(decoder.decode(value, { stream: true }));
    }
    const tail = decoder.decode();
    if (tail) onChunk(tail);
  },
};
