"use client";

import { useState } from "react";
import { emojify, legacyEmoji } from "@/lib/emoji";
import { formatDate } from "@/lib/format";
import type { Translate } from "@/lib/i18n";
import type { ChatSummary } from "@/lib/types";
import { Avatar } from "./Avatar";
import { GroupBadge } from "./GroupBadge";

interface Props {
  t: Translate;
  locale: string;
  chats: ChatSummary[];
  selected: number | null;
  filter: string;
  onFilter: (value: string) => void;
  onSelect: (chat: ChatSummary) => void;
}

type Kind = "all" | "private" | "groups";

export function ChatList({ t, locale, chats, selected, filter, onFilter, onSelect }: Props) {
  const [kind, setKind] = useState<Kind>("all");
  const shown = chats.filter((c) => kind === "all" || (kind === "groups") === c.isGroup);
  const kinds: [Kind, string][] = [["all", t("filterAll")], ["private", t("filterPrivate")], ["groups", t("filterGroups")]];
  return (
    <nav className="chatlist">
      <input type="search" aria-label={t("filterChats")} placeholder={t("filterChats")} value={filter} onChange={(e) => onFilter(e.target.value)} />
      <div className="kinds" role="tablist" aria-label={t("chatKind")}>
        {kinds.map(([id, label]) => (
          <button key={id} role="tab" aria-selected={kind === id} onClick={() => setKind(id)}>{label}</button>
        ))}
      </div>
      <ul>
        {shown.map((chat) => (
          <li key={chat.id}>
            <button className={`chat${chat.isGroup ? " group" : ""}${chat.id === selected ? " current" : ""}`} onClick={() => onSelect(chat)}>
              <Avatar seed={chat.avatarSeed} group={chat.isGroup} />
              <span className="chat-body">
                <span className="chat-title">{legacyEmoji(chat.title) || "—"}</span>
                <span className="chat-date muted">{formatDate(chat.lastMs, locale)}</span>
                <span className="chat-preview muted">
                  {chat.lastNotice ? `${chat.lastNotice === "link" ? "🔗" : "📎"} ${t(chat.lastNotice === "link" ? "noticeLink" : "noticeAttachment")}` : emojify(chat.lastPreview ?? "")}
                </span>
                {chat.isGroup && <span className="chat-kind"><GroupBadge t={t} chat={chat} /></span>}
              </span>
            </button>
          </li>
        ))}
        {shown.length === 0 && <li className="muted empty">{t("noChatsOfKind")}</li>}
      </ul>
    </nav>
  );
}
