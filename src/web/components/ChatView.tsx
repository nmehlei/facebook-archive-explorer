"use client";

import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import type { Client } from "@/lib/api";
import { legacyEmoji } from "@/lib/emoji";
import { localDate } from "@/lib/format";
import type { Translate } from "@/lib/i18n";
import type { ChatSummary, Message, TimelineDay } from "@/lib/types";
import { Avatar } from "./Avatar";
import { DateField } from "./DateField";
import { GroupBadge } from "./GroupBadge";
import { MediaGallery } from "./MediaGallery";
import { MessageList } from "./MessageList";
import { Timeline } from "./Timeline";

type Api = Pick<Client, "messages" | "media" | "chatSearch" | "timeline" | "mediaList"> & Partial<Pick<Client, "save">>;

/** Open the chat at this message; a new key opens it again even for the same message. */
export interface Focus {
  id: number;
  key: number;
}

interface Props {
  api: Api;
  chat: ChatSummary;
  t: Translate;
  locale: string;
  /** The language of the page; the locale only says how dates and numbers are written. */
  language?: "en" | "de";
  focus: Focus | null;
  onBack: () => void;
}

type Scroll = { to: "bottom" } | { to: "message"; id: number } | { top: number; height: number } | null;

/** Shows the newest messages and pages older ones in when scrolling up, so even a huge chat opens at once. */
export function ChatView({ api, chat, t, locale, language = "en", focus, onBack }: Props) {
  const [items, setItems] = useState<Message[]>([]);
  const [more, setMore] = useState({ before: false, after: false });
  const [error, setError] = useState<string | null>(null);
  const [loaded, setLoaded] = useState(false);
  const [highlight, setHighlight] = useState<number | null>(null);
  const [days, setDays] = useState<TimelineDay[]>([]);
  const [gallery, setGallery] = useState(false);
  const [query, setQuery] = useState("");
  const [hits, setHits] = useState<{ id: number }[]>([]);
  const [hitAt, setHitAt] = useState(0);
  const scroller = useRef<HTMLDivElement>(null);
  const scroll = useRef<Scroll>(null);
  const busy = useRef(false);

  const show = useCallback((page: { items: Message[]; hasMoreBefore: boolean; hasMoreAfter: boolean }, to: Scroll, mark: number | null) => {
    scroll.current = to;
    setItems(page.items);
    setMore({ before: page.hasMoreBefore, after: page.hasMoreAfter });
    setHighlight(mark);
    setLoaded(true);
  }, []);

  useEffect(() => {
    let live = true;
    /* eslint-disable react-hooks/set-state-in-effect */
    setItems([]);
    setLoaded(false);
    setError(null);
    setHits([]);
    setQuery("");
    setGallery(false);
    /* eslint-enable react-hooks/set-state-in-effect */
    api.messages(chat.id, focus ? { around: focus.id } : {}).then(
      (page) => live && show(page, focus ? { to: "message", id: focus.id } : { to: "bottom" }, focus?.id ?? null),
      (e: Error) => live && setError(e.message),
    );
    api.timeline(chat.id).then((d) => live && setDays(d), () => undefined);
    return () => {
      live = false;
    };
  }, [api, chat.id, focus, show]);

  useLayoutEffect(() => {
    const el = scroller.current;
    const wanted = scroll.current;
    if (el && wanted) {
      if ("top" in wanted) {
        el.scrollTop = el.scrollHeight - wanted.height + wanted.top;
      } else if (wanted.to === "message") {
        el.querySelector(`[data-id="${wanted.id}"]`)?.scrollIntoView?.({ block: "center" });
      } else {
        el.scrollTop = el.scrollHeight;
      }
    }
    scroll.current = null;
  }, [items]);

  async function jump(where: { around?: number; aroundTs?: number }, mark: number | null) {
    try {
      const page = await api.messages(chat.id, where);
      const target = mark ?? (page.items.find((m) => m.ts >= (where.aroundTs ?? 0)) ?? page.items[page.items.length - 1])?.id ?? null;
      show(page, target === null ? null : { to: "message", id: target }, mark);
    } catch (e) {
      setError((e as Error).message);
    }
  }

  const loadEarlier = useCallback(async () => {
    if (busy.current || items.length === 0) {
      return;
    }
    busy.current = true;
    try {
      const page = await api.messages(chat.id, { before: items[0]!.id });
      const el = scroller.current;
      scroll.current = { top: el?.scrollTop ?? 0, height: el?.scrollHeight ?? 0 };
      setItems((current) => [...page.items, ...current]);
      setMore((m) => ({ ...m, before: page.hasMoreBefore }));
    } catch (e) {
      setError((e as Error).message);
    } finally {
      busy.current = false;
    }
  }, [api, chat.id, items]);

  const loadLater = useCallback(async () => {
    if (busy.current || items.length === 0) {
      return;
    }
    busy.current = true;
    try {
      const page = await api.messages(chat.id, { after: items[items.length - 1]!.id });
      setItems((current) => [...current, ...page.items]);
      setMore((m) => ({ ...m, after: page.hasMoreAfter }));
    } catch (e) {
      setError((e as Error).message);
    } finally {
      busy.current = false;
    }
  }, [api, chat.id, items]);

  async function search() {
    try {
      const found = await api.chatSearch(chat.id, query);
      setHits(found);
      setHitAt(0);
      if (found[0]) {
        await jump({ around: found[0].id }, found[0].id);
      }
    } catch (e) {
      setError((e as Error).message);
    }
  }

  function step(delta: number) {
    const next = (hitAt + delta + hits.length) % hits.length;
    setHitAt(next);
    void jump({ around: hits[next]!.id }, hits[next]!.id);
  }

  function jumpToDate(value: string) {
    const [y, m, d] = value.split("-").map(Number);
    // typing a year fires a change per digit: only a complete year counts
    if (y && y >= 1000 && m && d) {
      void jump({ aroundTs: localDate(y, m, d) }, null);
    }
  }

  return (
    <section className={chat.isGroup ? "chatview group" : "chatview"}>
      <header className="chathead">
        <button className="link back" onClick={onBack}>← {t("back")}</button>
        <Avatar seed={chat.avatarSeed} group={chat.isGroup} size={40} />
        <div className="chathead-text">
          <h2>{legacyEmoji(chat.title) || "—"}</h2>
          <span className="chathead-kind muted">
            {chat.isGroup ? <GroupBadge t={t} chat={chat} /> : <span>{t("privateChat")}</span>}
            <span>{t("messageCount", { count: chat.messageCount })}</span>
          </span>
        </div>
      </header>
      <div className="tools">
        <form onSubmit={(e) => { e.preventDefault(); void search(); }}>
          <input type="search" aria-label={t("searchInChat")} placeholder={t("searchInChat")} value={query} onChange={(e) => setQuery(e.target.value)} />
        </form>
        {hits.length > 0 && (
          <span className="row">
            <button className="link" onClick={() => step(-1)}>{t("previous")}</button>
            <span className="muted">{t("hitOf", { i: hitAt + 1, n: hits.length })}</span>
            <button className="link" onClick={() => step(1)}>{t("next")}</button>
          </span>
        )}
        <DateField label={t("jumpToDate")} locale={locale} language={language} onChange={jumpToDate} />
        <button className="link" onClick={() => setGallery((g) => !g)}>{t("gallery")}</button>
      </div>
      <Timeline t={t} locale={locale} days={days} onJump={(ts) => void jump({ aroundTs: ts }, null)} />
      {gallery && <MediaGallery api={api} t={t} chatId={chat.id} onClose={() => setGallery(false)} />}
      {error && <p className="banner failed" role="alert">{error}</p>}
      <div
        className="scroller"
        ref={scroller}
        onScroll={(e) => e.currentTarget.scrollTop < 120 && more.before && void loadEarlier()}
      >
        {more.before && <button className="button secondary more" onClick={() => void loadEarlier()}>{t("loadEarlier")}</button>}
        {loaded && items.length === 0 && <p className="muted">{t("emptyChat")}</p>}
        <MessageList t={t} locale={locale} group={chat.isGroup} messages={items} loadMedia={api.media} onSave={api.save} highlight={highlight} />
        {more.after && <button className="button secondary more" onClick={() => void loadLater()}>{t("loadLater")}</button>}
      </div>
    </section>
  );
}
