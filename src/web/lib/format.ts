import type { Message } from "./types";

export function dayKey(ts: number): string {
  const d = new Date(ts);
  return `${d.getFullYear()}-${d.getMonth() + 1}-${d.getDate()}`;
}

export function formatDay(ts: number, locale: string): string {
  return new Intl.DateTimeFormat(locale, { dateStyle: "full" }).format(new Date(ts));
}

export function formatTime(ts: number, locale: string): string {
  return new Intl.DateTimeFormat(locale, { timeStyle: "short" }).format(new Date(ts));
}

export function formatDate(ts: number | null, locale: string): string {
  return ts === null ? "" : new Intl.DateTimeFormat(locale, { dateStyle: "medium" }).format(new Date(ts));
}

export function formatDuration(seconds: number): string {
  const minutes = Math.floor(seconds / 60);
  const rest = seconds % 60;
  if (minutes === 0) {
    return `${rest} s`;
  }
  return rest === 0 ? `${minutes} min` : `${minutes} min ${rest} s`;
}

export type Row = { kind: "day"; key: string; ts: number } | { kind: "message"; message: Message; showSender: boolean };

/** Day dividers between messages; a sender is named when someone else spoke before, but never for yourself. */
export function rowsOf(messages: Message[], group: boolean): Row[] {
  const rows: Row[] = [];
  let previous: Message | null = null;
  for (const message of messages) {
    const newDay = previous === null || dayKey(previous.ts) !== dayKey(message.ts);
    if (newDay) {
      rows.push({ kind: "day", key: `day-${message.id}`, ts: message.ts });
    }
    rows.push({ kind: "message", message, showSender: group && !message.mine && (newDay || previous?.sender !== message.sender) });
    previous = message;
  }
  return rows;
}
