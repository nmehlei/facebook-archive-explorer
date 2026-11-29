import type { Translate } from "@/lib/i18n";
import type { ChatSummary } from "@/lib/types";

/** Marks a group chat, with the number of people where the download lists them. */
export function GroupBadge({ t, chat }: { t: Translate; chat: ChatSummary }) {
  return (
    <span className="badge">
      <svg viewBox="0 0 24 24" width="13" height="13" fill="currentColor" aria-hidden="true">
        <circle cx="8.5" cy="8" r="3.4" />
        <circle cx="16.5" cy="9" r="2.8" />
        <path d="M2.5 19c0-3.3 2.7-5.5 6-5.5s6 2.2 6 5.5zM15.5 19c0-2-.5-3.6-1.5-5 3 0 7.5 1.6 7.5 5z" />
      </svg>
      <span>{t("groupChat")}</span>
      {chat.participantCount > 0 && <span className="badge-count">{t("people", { count: chat.participantCount })}</span>}
    </span>
  );
}
