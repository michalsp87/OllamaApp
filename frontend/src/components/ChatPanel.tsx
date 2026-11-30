import { useEffect, useRef, useState, type KeyboardEvent } from "react";
import type { ChatMessage, Conversation } from "../types";

interface ChatPanelProps {
  conversation: Conversation | null;
  busy: boolean;
  onSend: (text: string) => void;
  onCreate: () => void;
}

export function ChatPanel({ conversation, busy, onSend, onCreate }: ChatPanelProps) {
  const [input, setInput] = useState("");
  const bottomRef = useRef<HTMLDivElement>(null);

  // Keep the newest message in view.
  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [conversation?.messages]);

  // Clear the draft when switching conversations.
  useEffect(() => setInput(""), [conversation?.id]);

  if (!conversation) {
    return (
      <main className="chat empty-state">
        <h2>Witaj w Ollama Chat</h2>
        <p>Utwórz nowy czat, żeby zacząć rozmowę z modelem.</p>
        <button className="btn-primary" onClick={onCreate}>
          + Nowy czat
        </button>
      </main>
    );
  }

  const visible = conversation.messages.filter((m) => m.role !== "system");

  const submit = () => {
    const text = input.trim();
    if (!text || busy) return;
    setInput("");
    onSend(text);
  };

  const handleKey = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      submit();
    }
  };

  return (
    <main className="chat">
      <header className="chat-header">
        <h2>{conversation.title}</h2>
        <span className="badge">{conversation.model}</span>
      </header>

      <div className="messages">
        {visible.length === 0 && <p className="muted">Napisz pierwszą wiadomość poniżej.</p>}
        {visible.map((m) => (
          <MessageBubble key={m.id} message={m} streaming={busy && m.role === "assistant" && m.content === ""} />
        ))}
        <div ref={bottomRef} />
      </div>

      <div className="composer">
        <textarea
          value={input}
          onChange={(e) => setInput(e.target.value)}
          onKeyDown={handleKey}
          placeholder="Napisz wiadomość… (Enter — wyślij, Shift+Enter — nowa linia)"
          rows={2}
          disabled={busy}
        />
        <button className="btn-primary" onClick={submit} disabled={busy || !input.trim()}>
          {busy ? "Generuję…" : "Wyślij"}
        </button>
      </div>
    </main>
  );
}

function MessageBubble({ message, streaming }: { message: ChatMessage; streaming: boolean }) {
  return (
    <div className={`bubble-row ${message.role}`}>
      <div className="bubble">
        <div className="bubble-role">{message.role === "user" ? "Ty" : "AI"}</div>
        <div className="bubble-text">{streaming ? "…" : message.content}</div>
      </div>
    </div>
  );
}
