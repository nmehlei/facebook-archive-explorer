import { formatDate } from "@/lib/format";
import type { Translate } from "@/lib/i18n";
import type { ChatSummary } from "@/lib/types";

interface Props {
  t: Translate;
  locale: string;
  chats: ChatSummary[];
  selected: number | null;
  filter: string;
  onFilter: (value: string) => void;
  onSelect: (chat: ChatSummary) => void;
}

export function ChatList({ t, locale, chats, selected, filter, onFilter, onSelect }: Props) {
  return (
    <nav className="chatlist">
      <input type="search" aria-label={t("filterChats")} placeholder={t("filterChats")} value={filter} onChange={(e) => onFilter(e.target.value)} />
      <ul>
        {chats.map((chat) => (
          <li key={chat.id}>
            <button className={chat.id === selected ? "chat current" : "chat"} onClick={() => onSelect(chat)}>
              <span className="chat-title">{chat.title || "—"}</span>
              <span className="chat-date muted">{formatDate(chat.lastMs, locale)}</span>
              <span className="chat-preview muted">{chat.lastPreview ?? ""}</span>
            </button>
          </li>
        ))}
      </ul>
    </nav>
  );
}
