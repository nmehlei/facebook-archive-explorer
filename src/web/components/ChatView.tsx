"use client";

import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import type { Client } from "@/lib/api";
import type { Translate } from "@/lib/i18n";
import type { ChatSummary, Message } from "@/lib/types";
import { MessageList } from "./MessageList";

interface Props {
  api: Pick<Client, "messages" | "media"> & Partial<Pick<Client, "save">>;
  chat: ChatSummary;
  t: Translate;
  locale: string;
  onBack: () => void;
}

type Scroll = { to: "bottom" } | { top: number; height: number } | null;

/** Shows the newest messages and pages older ones in when scrolling up, so even a huge chat opens at once. */
export function ChatView({ api, chat, t, locale, onBack }: Props) {
  const [items, setItems] = useState<Message[]>([]);
  const [more, setMore] = useState({ before: false, after: false });
  const [error, setError] = useState<string | null>(null);
  const [loaded, setLoaded] = useState(false);
  const scroller = useRef<HTMLDivElement>(null);
  const scroll = useRef<Scroll>(null);
  const busy = useRef(false);

  useEffect(() => {
    let live = true;
    /* eslint-disable react-hooks/set-state-in-effect */
    setItems([]);
    setLoaded(false);
    setError(null);
    /* eslint-enable react-hooks/set-state-in-effect */
    api.messages(chat.id, {}).then(
      (page) => {
        if (live) {
          scroll.current = { to: "bottom" };
          setItems(page.items);
          setMore({ before: page.hasMoreBefore, after: page.hasMoreAfter });
          setLoaded(true);
        }
      },
      (e: Error) => live && setError(e.message),
    );
    return () => {
      live = false;
    };
  }, [api, chat.id]);

  useLayoutEffect(() => {
    const el = scroller.current;
    const wanted = scroll.current;
    if (el && wanted) {
      el.scrollTop = "to" in wanted ? el.scrollHeight : el.scrollHeight - wanted.height + wanted.top;
    }
    scroll.current = null;
  }, [items]);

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

  return (
    <section className="chatview">
      <header className="chathead">
        <button className="link back" onClick={onBack}>← {t("back")}</button>
        <h2>{chat.title || "—"}</h2>
        <span className="muted">{t("messageCount", { count: chat.messageCount })}</span>
      </header>
      {error && <p className="banner failed" role="alert">{error}</p>}
      <div
        className="scroller"
        ref={scroller}
        onScroll={(e) => e.currentTarget.scrollTop < 120 && more.before && void loadEarlier()}
      >
        {more.before && <button className="button secondary more" onClick={() => void loadEarlier()}>{t("loadEarlier")}</button>}
        {loaded && items.length === 0 && <p className="muted">{t("emptyChat")}</p>}
        <MessageList t={t} locale={locale} messages={items} loadMedia={api.media} onSave={api.save} />
        {more.after && <button className="button secondary more" onClick={() => void loadLater()}>{t("loadLater")}</button>}
      </div>
    </section>
  );
}
