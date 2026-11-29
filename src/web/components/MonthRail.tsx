import { formatMonth } from "@/lib/format";
import { monthsOf, monthStart } from "@/lib/timeline";
import type { Translate } from "@/lib/i18n";
import type { TimelineDay } from "@/lib/types";

interface Props {
  t: Translate;
  locale: string;
  days: TimelineDay[];
  /** "YYYY-MM" of the month the person jumped to last. */
  current: string | null;
  onJump: (ts: number, month: string) => void;
}

/** The months of a chat, newest first under their years; a click opens the chat at that month. */
export function MonthRail({ t, locale, days, current, onJump }: Props) {
  const months = monthsOf(days);
  if (months.length === 0) {
    return null;
  }
  const most = Math.max(...months.map((m) => m.count));
  const years = new Map<string, typeof months>();
  for (const m of [...months].reverse()) {
    const year = m.month.slice(0, 4);
    years.set(year, [...(years.get(year) ?? []), m]);
  }
  const short = new Intl.DateTimeFormat(locale, { month: "short" });
  return (
    <nav className="rail" aria-label={t("timeline")}>
      {[...years].map(([year, list]) => (
        <section key={year}>
          <h4 className="yr">{year}</h4>
          {list.map((m) => (
            <button
              key={m.month}
              className="mo"
              aria-current={m.month === current ? "true" : undefined}
              aria-label={`${formatMonth(monthStart(m.month), locale)} · ${m.count.toLocaleString(locale)}`}
              onClick={() => onJump(monthStart(m.month), m.month)}
            >
              <em>{short.format(new Date(monthStart(m.month)))}</em>
              <i data-bar style={{ width: `${Math.max(8, Math.round((m.count / most) * 100))}%` }} />
            </button>
          ))}
        </section>
      ))}
    </nav>
  );
}
