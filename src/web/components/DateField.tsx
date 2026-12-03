"use client";

import { useRef, useState } from "react";
import { dateHint, parseDate, writeDate } from "@/lib/dates";
import { translator, type Locale } from "@/lib/i18n";

interface Props {
  label: string;
  locale: string;
  language: Locale;
  /** "YYYY-MM-DD", or "" when the field was emptied. */
  onChange: (iso: string) => void;
}

/**
 * The browser's own date field follows the browser's language, whatever the page says. So dates are typed in the
 * chosen layout here; the browser's calendar is still offered by the button.
 */
export function DateField({ label, locale, language, onChange }: Props) {
  const [text, setText] = useState("");
  const picker = useRef<HTMLInputElement>(null);
  const t = translator(language);

  function type(value: string) {
    setText(value);
    const iso = parseDate(value, locale);
    if (iso || value === "") {
      onChange(iso ?? "");
    }
  }

  return (
    <span className="datefield">
      <input type="text" inputMode="numeric" aria-label={label} title={label} placeholder={dateHint(locale, language)} value={text} onChange={(e) => type(e.target.value)} />
      <button type="button" className="calendar" aria-label={`${t("openCalendar")}: ${label}`} onClick={() => picker.current?.showPicker?.()}>
        <svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
          <rect x="3" y="5" width="18" height="16" rx="3" />
          <path d="M3 10h18M8 3v4M16 3v4" />
        </svg>
      </button>
      <input
        ref={picker}
        className="native-date"
        type="date"
        tabIndex={-1}
        aria-hidden="true"
        onChange={(e) => {
          setText(e.target.value ? writeDate(e.target.value, locale) : "");
          onChange(e.target.value);
        }}
      />
    </span>
  );
}
