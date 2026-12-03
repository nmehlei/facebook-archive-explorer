"use client";

import { useEffect, useRef } from "react";
import { dateLocale, type DatePreference } from "@/lib/dates";
import { formatDate } from "@/lib/format";
import { LOCALES, type Locale, type Translate } from "@/lib/i18n";
import type { Preferences } from "@/lib/types";
import { DesignPreview } from "./DesignPreview";

interface Props {
  t: Translate;
  preferences: Preferences;
  /** The language shown now, also when none was chosen. */
  uiLocale: Locale;
  browserLocale: string;
  onChange: (preferences: Preferences) => void;
  onClose: () => void;
}

const stripes = (colours: string[], vertical: boolean, weights?: number[]) => {
  const total = (weights ?? colours.map(() => 1)).reduce((a, b) => a + b, 0);
  let at = 0;
  return colours.map((fill, i) => {
    const size = ((weights?.[i] ?? 1) / total) * (vertical ? 60 : 36);
    const rect = vertical ? <rect key={i} x={at} width={size} height="36" fill={fill} /> : <rect key={i} y={at} width="60" height={size} fill={fill} />;
    at += size;
    return rect;
  });
};

// drawn here: flag emoji do not exist on Windows
const FLAGS: Record<Locale, React.ReactNode> = {
  en: (
    <>
      <rect width="60" height="36" fill="#012169" />
      <path d="M0 0 60 36M60 0 0 36" stroke="#fff" strokeWidth="7" />
      <path d="M0 0 60 36M60 0 0 36" stroke="#C8102E" strokeWidth="3" />
      <path d="M30 0v36M0 18h60" stroke="#fff" strokeWidth="12" />
      <path d="M30 0v36M0 18h60" stroke="#C8102E" strokeWidth="7" />
    </>
  ),
  de: stripes(["#000", "#DD0000", "#FFCE00"], false),
  es: stripes(["#AA151B", "#F1BF00", "#AA151B"], false, [1, 2, 1]),
  fr: stripes(["#002654", "#fff", "#CE1126"], true),
  it: stripes(["#009246", "#fff", "#CE2B37"], true),
  nl: stripes(["#AE1C28", "#fff", "#21468B"], false),
};

function Flag({ code }: { code: Locale }) {
  return (
    <svg data-flag={code} viewBox="0 0 60 36" width="30" height="18" aria-hidden="true">
      {FLAGS[code]}
    </svg>
  );
}

const SAMPLE = new Date(2024, 11, 31).getTime();

export function SettingsDialog({ t, preferences, uiLocale, browserLocale, onChange, onClose }: Props) {
  const dialog = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const before = document.activeElement as HTMLElement | null;
    dialog.current?.focus();
    const key = (e: KeyboardEvent) => e.key === "Escape" && onClose();
    window.addEventListener("keydown", key);
    return () => {
      window.removeEventListener("keydown", key);
      before?.focus();
    };
  }, [onClose]);

  const example = (choice: DatePreference) => formatDate(SAMPLE, dateLocale(choice, browserLocale));
  const themes = [["auto", t("themeAuto")], ["light", t("themeLight")], ["dark", t("themeDark")]] as const;
  const designs = [["modern", t("designModern")], ["retro", t("designRetro")]] as const;

  return (
    <div className="overlay" onClick={(e) => e.target === e.currentTarget && onClose()}>
      <div className="dialog settings" role="dialog" aria-modal="true" aria-labelledby="settings-title" tabIndex={-1} ref={dialog}>
        <div className="row">
          <h2 id="settings-title">{t("settings")}</h2>
          <span className="spacer" />
          <button className="link" onClick={onClose}>{t("close")}</button>
        </div>
        <fieldset>
          <legend>{t("design")}</legend>
          <div className="choices designs">
            {designs.map(([value, label]) => (
              <label key={value}>
                <input type="radio" name="design" checked={preferences.design === value} onChange={() => onChange({ ...preferences, design: value })} />
                <DesignPreview design={value} />
                <span>{label}</span>
              </label>
            ))}
          </div>
        </fieldset>
        <fieldset>
          <legend>{t("theme")}</legend>
          <div className="choices">
            {themes.map(([value, label]) => (
              <label key={value}>
                <input type="radio" name="theme" checked={preferences.theme === value} onChange={() => onChange({ ...preferences, theme: value })} />
                {label}
              </label>
            ))}
          </div>
        </fieldset>
        <fieldset>
          <legend>{t("language")}</legend>
          <div className="choices">
            {LOCALES.map(([value, label]) => (
              <label key={value}>
                <input type="radio" name="language" checked={uiLocale === value} onChange={() => onChange({ ...preferences, language: value })} />
                <Flag code={value} />
                {label}
              </label>
            ))}
          </div>
        </fieldset>
        <label className="field">
          <span>{t("dateLayout")}</span>
          <select aria-label={t("dateLayout")} value={preferences.dates} onChange={(e) => onChange({ ...preferences, dates: e.target.value as DatePreference })}>
            <option value="auto">{t("datesAuto", { example: example("auto") })}</option>
            <option value="de-DE">{example("de-DE")} (Deutsch)</option>
            <option value="en-GB">{example("en-GB")} (English, UK)</option>
            <option value="en-US">{example("en-US")} (English, US)</option>
          </select>
        </label>
      </div>
    </div>
  );
}
