"use client";

import { useState } from "react";
import type { Client } from "@/lib/api";
import { DateField } from "./DateField";
import { emojify, legacyEmoji } from "@/lib/emoji";
import { localDate } from "@/lib/format";
import { formatDate } from "@/lib/format";
import type { Locale, Translate } from "@/lib/i18n";
import type { SearchFilters, SearchHit } from "@/lib/types";

interface Props {
  api: Pick<Client, "search">;
  t: Translate;
  locale: string;
  language?: Locale;
  onOpen: (hit: SearchHit) => void;
}

const day = (value: string) => {
  const [y, m, d] = value.split("-").map(Number);
  return localDate(y!, m!, d!);
};

export function SearchPanel({ api, t, locale, language = "en", onOpen }: Props) {
  const [q, setQ] = useState("");
  const [who, setWho] = useState<"all" | "mine" | "others">("all");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [media, setMedia] = useState(false);
  const [found, setFound] = useState<{ filters: SearchFilters; hits: SearchHit[]; total: number } | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function run(filters: SearchFilters, offset: number, before: SearchHit[]) {
    setError(null);
    try {
      const result = await api.search(filters, offset);
      setFound({ filters, hits: [...before, ...result.hits], total: result.total });
    } catch (e) {
      setError((e as Error).message);
    }
  }

  function submit() {
    const filters: SearchFilters = { q };
    if (who !== "all") {
      filters.mine = who === "mine";
    }
    if (from) {
      filters.from = day(from);
    }
    if (to) {
      filters.to = day(to) + 24 * 3600 * 1000 - 1;
    }
    if (media) {
      filters.media = true;
    }
    void run(filters, 0, []);
  }

  return (
    <section className="searchpanel">
      <form className="filters" onSubmit={(e) => { e.preventDefault(); submit(); }}>
        <input type="search" aria-label={t("searchPlaceholder")} placeholder={t("searchPlaceholder")} value={q} onChange={(e) => setQ(e.target.value)} />
        <label>{t("searchWho")}{" "}
          <select aria-label={t("searchWho")} value={who} onChange={(e) => setWho(e.target.value as typeof who)}>
            <option value="all">{t("whoAll")}</option>
            <option value="mine">{t("whoMine")}</option>
            <option value="others">{t("whoOthers")}</option>
          </select>
        </label>
        <DateField label={t("searchFrom")} locale={locale} language={language} onChange={setFrom} />
        <DateField label={t("searchTo")} locale={locale} language={language} onChange={setTo} />
        <label className="tick"><input type="checkbox" checked={media} onChange={(e) => setMedia(e.target.checked)} /> {t("searchMedia")}</label>
        <button className="button" type="submit">{t("search")}</button>
      </form>
      {error && <p className="banner failed" role="alert">{error}</p>}
      {found && (
        <>
          <p className="muted">{found.total === 0 ? t("searchNone") : t("searchTotal", { count: found.total })}</p>
          <ul className="hits">
            {found.hits.map((hit) => (
              <li key={hit.messageId}>
                <button className="hit" onClick={() => onOpen(hit)}>
                  <span className="hit-title">{legacyEmoji(hit.chatTitle)} · {formatDate(hit.ts, locale)}</span>
                  <span className="hit-text"><b>{legacyEmoji(hit.sender)}:</b> <Snippet text={hit.snippet} /></span>
                </button>
              </li>
            ))}
          </ul>
          {found.hits.length < found.total && (
            <button className="button secondary" onClick={() => void run(found.filters, found.hits.length, found.hits)}>{t("showMore")}</button>
          )}
        </>
      )}
    </section>
  );
}

/** The server marks matches with control characters 1 and 2. */
function Snippet({ text }: { text: string }) {
  return <>{text.split(/[\u0001\u0002]/).map((part, i) => (i % 2 === 1 ? <mark key={i}>{emojify(part)}</mark> : emojify(part)))}</>;
}
