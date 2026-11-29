"use client";

import { useState } from "react";
import { emojify, legacyEmoji } from "@/lib/emoji";
import { formatDate } from "@/lib/format";
import type { Translate } from "@/lib/i18n";
import type { ChatSummary } from "@/lib/types";
import { Avatar } from "./Avatar";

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
            <button className={chat.id === selected ? "chat current" : "chat"} onClick={() => onSelect(chat)}>
              <Avatar name={chat.title || "?"} group={chat.isGroup} />
              <span className="chat-body">
                <span className="chat-title">{legacyEmoji(chat.title) || "—"}</span>
                <span className="chat-date muted">{formatDate(chat.lastMs, locale)}</span>
                <span className="chat-preview muted">{emojify(chat.lastPreview ?? "")}</span>
                <span className="chat-kind muted">
                  {chat.isGroup ? <><span className="badge">{t("groupChat")}</span>{chat.participantCount > 0 && t("people", { count: chat.participantCount })}</> : t("privateChat")}
                </span>
              </span>
            </button>
          </li>
        ))}
        {shown.length === 0 && <li className="muted empty">{t("noChatsOfKind")}</li>}
      </ul>
    </nav>
  );
}
