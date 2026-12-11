import type { ConversationSummary } from "../types";

interface SidebarProps {
  id?: string;
  conversations: ConversationSummary[];
  activeId: string | null;
  models: string[];
  selectedModel: string;
  disabled: boolean;
  onSelectModel: (model: string) => void;
  onNew: () => void;
  onSelect: (id: string) => void;
  onDelete: (id: string) => void;
}

export function Sidebar({
  id,
  conversations,
  activeId,
  models,
  selectedModel,
  disabled,
  onSelectModel,
  onNew,
  onSelect,
  onDelete,
}: SidebarProps) {
  return (
    <aside id={id} className="sidebar">
      <div className="sidebar-top">
        <button className="btn-primary" onClick={onNew} disabled={disabled}>
          + Nowy czat
        </button>
        <label className="model-picker">
          <span>Model</span>
          <select
            value={selectedModel}
            onChange={(e) => onSelectModel(e.target.value)}
            disabled={disabled}
          >
            {models.length === 0 && <option value={selectedModel}>{selectedModel}</option>}
            {models.map((m) => (
              <option key={m} value={m}>
                {m}
              </option>
            ))}
          </select>
        </label>
      </div>

      <ul className="conversation-list">
        {conversations.map((c) => (
          <li key={c.id} className={c.id === activeId ? "active" : ""}>
            <button
              className="conversation-item"
              onClick={() => onSelect(c.id)}
              disabled={disabled}
              title={c.title}
            >
              <span className="conversation-title">{c.title}</span>
              <span className="conversation-meta">
                {c.model} · {c.messageCount} msg
              </span>
            </button>
            <button
              className="icon-btn"
              aria-label="Usuń czat"
              onClick={() => onDelete(c.id)}
              disabled={disabled}
            >
              ×
            </button>
          </li>
        ))}
        {conversations.length === 0 && <li className="empty-hint">Brak czatów — zacznij nowy.</li>}
      </ul>
    </aside>
  );
}
