import { localDate } from "./format";
import type { Locale } from "./i18n";

export type DatePreference = "auto" | "de-DE" | "en-GB" | "en-US";

/** The locale dates and numbers are written in: the chosen layout, otherwise the browser's. */
export function dateLocale(preference: DatePreference, browser: string | undefined): string {
  return preference === "auto" ? browser || "en-GB" : preference;
}

type Part = "day" | "month" | "year";

function layout(locale: string): Intl.DateTimeFormatPart[] {
  return new Intl.DateTimeFormat(locale, { day: "2-digit", month: "2-digit", year: "numeric", calendar: "gregory", numberingSystem: "latn" })
    .formatToParts(new Date(2001, 10, 22));
}

const orderOf = (locale: string) => layout(locale).map((p) => p.type).filter((t): t is Part => t === "day" || t === "month" || t === "year");

/** E.g. "TT.MM.JJJJ" or "MM/DD/YYYY": what to type. */
const HINT_WORDS: Record<Locale, { day: string; month: string; year: string }> = {
  en: { day: "DD", month: "MM", year: "YYYY" },
  de: { day: "TT", month: "MM", year: "JJJJ" },
  es: { day: "DD", month: "MM", year: "AAAA" },
  fr: { day: "JJ", month: "MM", year: "AAAA" },
  it: { day: "GG", month: "MM", year: "AAAA" },
  nl: { day: "DD", month: "MM", year: "JJJJ" },
};

export function dateHint(locale: string, language: Locale): string {
  const words = HINT_WORDS[language];
  return layout(locale).map((p) => (p.type === "day" || p.type === "month" || p.type === "year" ? words[p.type] : p.value)).join("");
}

/** A complete typed date as "YYYY-MM-DD", or null while it is unfinished or if there is no such day. */
export function parseDate(text: string, locale: string): string | null {
  const iso = /^\s*(\d{4})-(\d{1,2})-(\d{1,2})\s*$/.exec(text);
  const numbers = iso ? iso.slice(1) : /^\s*(\d+)\D+(\d+)\D+(\d+)\D*$/.exec(text)?.slice(1);
  if (!numbers) {
    return null;
  }
  const order: Part[] = iso ? ["year", "month", "day"] : orderOf(locale);
  const value = Object.fromEntries(order.map((part, i) => [part, numbers[i]!])) as Record<Part, string>;
  if (value.year.length !== 4 || value.month.length > 2 || value.day.length > 2) {
    return null;
  }
  const [y, m, d] = [Number(value.year), Number(value.month), Number(value.day)];
  const date = new Date(localDate(y, m, d));
  if (date.getFullYear() !== y || date.getMonth() !== m - 1 || date.getDate() !== d) {
    return null;
  }
  return `${value.year}-${value.month.padStart(2, "0")}-${value.day.padStart(2, "0")}`;
}

/** "YYYY-MM-DD" written in the layout. */
export function writeDate(iso: string, locale: string): string {
  const [y, m, d] = iso.split("-").map(Number);
  const value: Record<string, string> = { day: String(d).padStart(2, "0"), month: String(m).padStart(2, "0"), year: String(y) };
  return layout(locale).map((p) => value[p.type] ?? p.value).join("");
}
