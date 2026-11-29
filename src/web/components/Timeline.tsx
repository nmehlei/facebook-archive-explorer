import { formatMonth } from "@/lib/format";
import { monthsOf, monthStart } from "@/lib/timeline";
import type { Translate } from "@/lib/i18n";
import type { TimelineDay } from "@/lib/types";

/** One bar per month; a click jumps to that month. */
export function Timeline({ t, locale, days, onJump }: { t: Translate; locale: string; days: TimelineDay[]; onJump: (ts: number) => void }) {
  const months = monthsOf(days);
  if (months.length === 0) {
    return null;
  }
  const most = Math.max(...months.map((m) => m.count));
  return (
    <div className="timeline" aria-label={t("timeline")}>
      {months.map((m) => (
        <button key={m.month} title={`${formatMonth(monthStart(m.month), locale)} · ${m.count.toLocaleString(locale)}`} onClick={() => onJump(monthStart(m.month))}>
          <span style={{ height: `${Math.max(8, (m.count / most) * 100)}%` }} />
        </button>
      ))}
    </div>
  );
}
