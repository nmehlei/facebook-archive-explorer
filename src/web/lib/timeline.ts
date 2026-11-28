import { localDate } from "./format";
import type { TimelineDay } from "./types";

export interface Month {
  month: string;
  count: number;
}

export function monthsOf(days: TimelineDay[]): Month[] {
  const months = new Map<string, number>();
  for (const { day, count } of days) {
    const month = day.slice(0, 7);
    months.set(month, (months.get(month) ?? 0) + count);
  }
  return [...months].map(([month, count]) => ({ month, count }));
}

/** The first local moment of "YYYY-MM". */
export function monthStart(month: string): number {
  const [year, number] = month.split("-").map(Number);
  return localDate(year!, number!, 1);
}
