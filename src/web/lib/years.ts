import type { ChatSummary } from "./types";

export interface YearGroup {
  /** null: chats without a date. */
  year: number | null;
  chats: ChatSummary[];
}

/** The chats under the local calendar year of their last message, newest year first; undated chats last. */
export function groupByYear(chats: ChatSummary[]): YearGroup[] {
  const byYear = new Map<number | null, ChatSummary[]>();
  for (const chat of chats) {
    const year = chat.lastMs === null ? null : new Date(chat.lastMs).getFullYear();
    const group = byYear.get(year);
    if (group) {
      group.push(chat);
    } else {
      byYear.set(year, [chat]);
    }
  }
  return [...byYear]
    .map(([year, list]) => ({ year, chats: list }))
    .sort((a, b) => (a.year === null ? 1 : b.year === null ? -1 : b.year - a.year));
}
