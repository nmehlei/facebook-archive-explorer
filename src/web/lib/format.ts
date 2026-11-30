import type { Message } from "./types";

/** A JavaScript Date holds at most ±8.64e15 ms; anything else (a broken timestamp) must not take the page down. */
const valid = (ts: number) => Number.isFinite(ts) && Math.abs(ts) <= 8.64e15;

/** A local date; years below 100 stay as written (new Date(50, …) would mean 1950). */
export function localDate(year: number, month: number, day: number): number {
  const date = new Date(2000, month - 1, day);
  date.setFullYear(year);
  return date.getTime();
}

export function dayKey(ts: number): string {
  if (!valid(ts)) {
    return "invalid";
  }
  const d = new Date(ts);
  return `${d.getFullYear()}-${d.getMonth() + 1}-${d.getDate()}`;
}

export function formatDay(ts: number, locale: string): string {
  if (!valid(ts)) {
    return "—";
  }
  return new Intl.DateTimeFormat(locale, { dateStyle: "full" }).format(new Date(ts));
}

export function formatTime(ts: number, locale: string): string {
  if (!valid(ts)) {
    return "—";
  }
  return new Intl.DateTimeFormat(locale, { timeStyle: "short" }).format(new Date(ts));
}

export function formatDate(ts: number | null, locale: string): string {
  if (ts === null) {
    return "";
  }
  if (!valid(ts)) {
    return "—";
  }
  return new Intl.DateTimeFormat(locale, { day: "2-digit", month: "2-digit", year: "numeric" }).format(new Date(ts));
}

export function formatMonth(ts: number, locale: string): string {
  if (!valid(ts)) {
    return "—";
  }
  return new Intl.DateTimeFormat(locale, { month: "long", year: "numeric" }).format(new Date(ts));
}

export function formatDuration(seconds: number): string {
  const minutes = Math.floor(seconds / 60);
  const rest = seconds % 60;
  if (minutes === 0) {
    return `${rest} s`;
  }
  return rest === 0 ? `${minutes} min` : `${minutes} min ${rest} s`;
}

export type Row = { kind: "day"; key: string; ts: number } | { kind: "turn"; key: string; messages: Message[] };

/** After this long a pause the same person starts a new turn, so the time of a late message is not hidden in an early one. */
const PAUSE_MS = 10 * 60_000;

/** Day dividers, and between them the runs of messages by one person: a turn. */
export function rowsOf(messages: Message[]): Row[] {
  const rows: Row[] = [];
  let previous: Message | null = null;
  for (const message of messages) {
    const newDay = previous === null || dayKey(previous.ts) !== dayKey(message.ts);
    if (newDay) {
      rows.push({ kind: "day", key: `day-${message.id}`, ts: message.ts });
    }
    const last = rows[rows.length - 1]!;
    if (!newDay && previous?.sender === message.sender && message.ts - previous.ts <= PAUSE_MS && last.kind === "turn") {
      last.messages.push(message);
    } else {
      rows.push({ kind: "turn", key: `turn-${message.id}`, messages: [message] });
    }
    previous = message;
  }
  return rows;
}
