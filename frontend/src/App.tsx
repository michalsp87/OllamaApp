import { useCallback, useEffect, useState } from "react";
import { api } from "./api";
import { auth, type AuthUser } from "./auth";
import { ChatPanel } from "./components/ChatPanel";
import { LoginScreen } from "./components/LoginScreen";
import { Sidebar } from "./components/Sidebar";
import type { AuthConfig, ChatMessage, Conversation, ConversationSummary, Health } from "./types";
import { useSidebar } from "./useSidebar";

/** Gate: asks the backend whether Google login is on, then shows the login screen or the chat. */
export default function App() {
  const [config, setConfig] = useState<AuthConfig | null>(null);
  const [configError, setConfigError] = useState<string | null>(null);
  const [token, setToken] = useState(() => auth.token());

  useEffect(() => auth.subscribe(() => setToken(auth.token())), []);

  useEffect(() => {
    api
      .authConfig()
      .then(setConfig)
      .catch((e) => setConfigError(errorText(e)));
  }, []);

  const handleLogin = useCallback((idToken: string) => auth.signIn(idToken), []);

  if (configError) {
    return (
      <main className="login">
        <div className="login-card">
          <h2>Ollama Chat</h2>
          <p className="error-text">Brak połączenia z backendem: {configError}</p>
        </div>
      </main>
    );
  }

  if (!config) {
    return (
      <main className="login">
        <p className="muted">Łączenie z backendem…</p>
      </main>
    );
  }

  if (config.enabled && !token) {
    return <LoginScreen clientId={config.googleClientId} onLogin={handleLogin} />;
  }

  // key: a different account gets a fresh chat state.
  const user = config.enabled ? auth.user() : null;
  return <ChatApp key={user?.email ?? "local"} user={user} />;
}

function ChatApp({ user }: { user: AuthUser | null }) {
  const [health, setHealth] = useState<Health | null>(null);
  const [models, setModels] = useState<string[]>([]);
  const [selectedModel, setSelectedModel] = useState("");
  const [conversations, setConversations] = useState<ConversationSummary[]>([]);
  const [activeId, setActiveId] = useState<string | null>(null);
  const [conversation, setConversation] = useState<Conversation | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const sidebar = useSidebar();

  const refreshList = useCallback(async () => {
    setConversations(await api.listConversations());
  }, []);

  const loadConversation = useCallback(async (id: string) => {
    setConversation(await api.getConversation(id));
  }, []);

  // Initial load: health, models, conversation list.
  useEffect(() => {
    (async () => {
      try {
        const [h, m, list] = await Promise.all([api.health(), api.models(), api.listConversations()]);
        setHealth(h);
        setModels(m);
        setSelectedModel(h.defaultModel);
        setConversations(list);
        if (list.length > 0) setActiveId(list[0].id);
      } catch (e) {
        setError(errorText(e));
      }
    })();
  }, []);

  useEffect(() => {
    if (!activeId) {
      setConversation(null);
      return;
    }
    loadConversation(activeId).catch((e) => setError(errorText(e)));
  }, [activeId, loadConversation]);

  const run = async (fn: () => Promise<void>) => {
    setError(null);
    try {
      await fn();
    } catch (e) {
      setError(errorText(e));
    }
  };

  const handleNew = () =>
    run(async () => {
      sidebar.closeOnMobile();
      const created = await api.createConversation({ model: selectedModel });
      await refreshList();
      setActiveId(created.id);
    });

  const handleDelete = (id: string) =>
    run(async () => {
      if (!window.confirm("Usunąć ten czat?")) return;
      await api.deleteConversation(id);
      if (id === activeId) setActiveId(null);
      await refreshList();
    });

  const handleSend = (text: string) => {
    if (!activeId) return;
    const id = activeId;

    // Optimistic UI: show the user's message and an empty assistant bubble that fills in as chunks arrive.
    const now = new Date().toISOString();
    const pendingUser: ChatMessage = { id: crypto.randomUUID(), role: "user", content: text, createdAt: now };
    const pendingAssistant: ChatMessage = { id: crypto.randomUUID(), role: "assistant", content: "", createdAt: now };
    setConversation((c) => (c ? { ...c, messages: [...c.messages, pendingUser, pendingAssistant] } : c));
    setBusy(true);

    run(async () => {
      try {
        await api.streamMessage(id, text, (chunk) =>
          setConversation((c) =>
            c
              ? {
                  ...c,
                  messages: c.messages.map((m) =>
                    m.id === pendingAssistant.id ? { ...m, content: m.content + chunk } : m,
                  ),
                }
              : c,
          ),
        );
      } finally {
        // Sync with the server (real ids, auto-generated title, saved history).
        await loadConversation(id);
        await refreshList();
        setBusy(false);
      }
    });
  };

  const handleSelect = (id: string) => {
    setActiveId(id);
    sidebar.closeOnMobile();
  };

  return (
    <div className={`layout ${sidebar.open ? "sidebar-open" : "sidebar-closed"}`}>
      {sidebar.isMobile && sidebar.open && (
        <div className="sidebar-backdrop" onClick={sidebar.close} aria-hidden="true" />
      )}

      <Sidebar
        id="sidebar"
        conversations={conversations}
        activeId={activeId}
        models={models}
        selectedModel={selectedModel}
        disabled={busy}
        onSelectModel={setSelectedModel}
        onNew={handleNew}
        onSelect={handleSelect}
        onDelete={handleDelete}
      />

      <div className="content">
        <div className={`status ${health?.ollamaReachable ? "ok" : "bad"}`}>
          <button
            className="menu-btn"
            onClick={sidebar.toggle}
            aria-label={sidebar.open ? "Zwiń panel czatów" : "Pokaż panel czatów"}
            aria-expanded={sidebar.open}
            aria-controls="sidebar"
          >
            ☰
          </button>
          <span className="status-dot" aria-hidden="true" />
          <span className="status-text">
            {health
              ? health.ollamaReachable
                ? `Ollama połączona (${health.ollamaUrl})`
                : `Brak połączenia z Ollamą (${health.ollamaUrl}) — sprawdź kontener`
              : "Łączenie z backendem…"}
          </span>
          {user && (
            <span className="userbar">
              {user.picture && <img src={user.picture} alt="" referrerPolicy="no-referrer" />}
              <span className="user-email">{user.email}</span>
              <button className="link-btn" onClick={() => auth.signOut()}>
                Wyloguj
              </button>
            </span>
          )}
        </div>

        {error && (
          <div className="error" role="alert">
            {error}
            <button className="icon-btn" onClick={() => setError(null)} aria-label="Zamknij">
              ×
            </button>
          </div>
        )}

        <ChatPanel conversation={conversation} busy={busy} onSend={handleSend} onCreate={handleNew} />
      </div>
    </div>
  );
}

function errorText(e: unknown): string {
  return e instanceof Error ? e.message : "Nieznany błąd";
}
