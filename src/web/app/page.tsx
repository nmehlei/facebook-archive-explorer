"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { CapsuleSetup } from "@/components/CapsuleSetup";
import { ChatList } from "@/components/ChatList";
import { ChatView, type Focus } from "@/components/ChatView";
import { MePicker } from "@/components/MePicker";
import { SearchPanel } from "@/components/SearchPanel";
import { FilePicker } from "@/components/FilePicker";
import { Guide } from "@/components/Guide";
import { client, takeToken, Unauthorized, type Client } from "@/lib/api";
import { translator, type Key, type Locale } from "@/lib/i18n";
import type { ChatSummary, Job, SearchHit, State } from "@/lib/types";

export default function Page() {
  const [locale, setLocale] = useState<Locale>("en");
  const [api, setApi] = useState<Client | null>(null);
  const [state, setState] = useState<State | null>(null);
  const [problem, setProblem] = useState<"noToken" | "unreachable" | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [picking, setPicking] = useState(false);
  const [changing, setChanging] = useState(false);
  const [tab, setTab] = useState<"chats" | "search" | "guide" | null>(null);
  const [focus, setFocus] = useState<Focus | null>(null);
  const [meKnown, setMeKnown] = useState(true);
  const [meVersion, setMeVersion] = useState(0);
  const [chats, setChats] = useState<ChatSummary[]>([]);
  const [filter, setFilter] = useState("");
  const [chat, setChat] = useState<ChatSummary | null>(null);
  const t = useMemo(() => translator(locale), [locale]);

  useEffect(() => {
    // the page is a static export: language and token are only known in the browser
    /* eslint-disable react-hooks/set-state-in-effect */
    setLocale(navigator.language.startsWith("de") ? "de" : "en");
    const token = takeToken();
    if (token) {
      setApi(client(token));
    } else {
      setProblem("noToken");
    }
    /* eslint-enable react-hooks/set-state-in-effect */
  }, []);

  useEffect(() => {
    document.documentElement.lang = locale;
  }, [locale]);

  const refresh = useCallback(async () => {
    if (!api) {
      return;
    }
    try {
      setState(await api.state());
      setProblem(null);
    } catch (e) {
      setProblem(e instanceof Unauthorized ? "noToken" : "unreachable");
    }
  }, [api]);

  const running = state?.job.state === "running";
  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    void refresh();
    const timer = window.setInterval(() => void refresh(), running ? 1000 : 5000);
    return () => window.clearInterval(timer);
  }, [refresh, running]);

  const act = useCallback(
    async (action: () => Promise<unknown>) => {
      setError(null);
      try {
        await action();
      } catch (e) {
        setError((e as Error).message);
      }
      await refresh();
    },
    [refresh],
  );

  const load = useCallback((dir: string | null) => api!.browse(dir), [api]);
  const capsule = state?.capsule ?? null;
  const setup = state !== null && (capsule === null || !capsule.available || changing);
  const readable = (capsule?.report?.chats ?? 0) > 0;
  const shown = tab ?? (readable ? "chats" : "guide");

  useEffect(() => {
    // the first look decides, and it stays: an import must not throw the person out of the guide
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setTab((current) => current ?? (state === null ? null : readable ? "chats" : "guide"));
  }, [state, readable]);
  const imports = capsule?.imports ?? 0;
  const generation = capsule?.generation ?? 0;

  useEffect(() => {
    // message and chat ids belong to one version of the capsule: after an import or re-read they mean something else
    /* eslint-disable react-hooks/set-state-in-effect */
    setChat(null);
    setFocus(null);
    /* eslint-enable react-hooks/set-state-in-effect */
  }, [generation]);

  useEffect(() => {
    if (!api || !readable || running || setup) {
      return;
    }
    let live = true;
    api.me().then((me) => live && setMeKnown(me.name !== null), () => undefined);
    return () => {
      live = false;
    };
  }, [api, readable, running, setup, imports, meVersion]);

  const openHit = useCallback(async (hit: SearchHit) => {
    if (!api) {
      return;
    }
    const found = (await api.chats("")).find((c) => c.id === hit.chatId);
    if (found) {
      setChat(found);
      setFocus({ id: hit.messageId, key: Date.now() });
      setTab("chats");
    }
  }, [api]);

  useEffect(() => {
    // the chat list follows the capsule: new after an import, empty while it is being changed
    if (!api || shown !== "chats" || !readable || running || setup) {
      return;
    }
    let live = true;
    api.chats(filter).then((list) => live && setChats(list), () => undefined);
    return () => {
      live = false;
    };
  }, [api, shown, readable, running, setup, filter, imports]);

  return (
    <main className={shown !== "guide" && readable ? "wide" : undefined}>
      <header>
        <div>
          <h1>{t("appName")}</h1>
          <p className="muted">{t("tagline")}</p>
        </div>
        <select aria-label={t("language")} value={locale} onChange={(event) => setLocale(event.target.value as Locale)}>
          <option value="en">English</option>
          <option value="de">Deutsch</option>
        </select>
      </header>

      {problem ? (
        <p className="card warning" role="alert">{t(problem)}</p>
      ) : (
        state && api && (
          <>
            {setup && (
              <CapsuleSetup
                t={t}
                initial={capsule?.path ?? state.suggested}
                missing={capsule && !capsule.available ? capsule.path : null}
                busy={running}
                onChoose={(path) => void act(async () => {
                  await api.choose(path);
                  setChanging(false);
                })}
                onCancel={capsule?.available ? () => setChanging(false) : undefined}
              />
            )}
            {error && <p className="banner failed" role="alert">{t("failed", { error })}</p>}
            <JobBanner job={state.job} t={t} />
            {capsule?.available && !setup && readable && (
              <div className="tabs" role="tablist">
                <button role="tab" aria-selected={shown === "chats"} onClick={() => setTab("chats")}>{t("tabChats")}</button>
                <button role="tab" aria-selected={shown === "search"} onClick={() => setTab("search")}>{t("tabSearch")}</button>
                <button role="tab" aria-selected={shown === "guide"} onClick={() => setTab("guide")}>{t("tabGuide")}</button>
              </div>
            )}
            {capsule?.available && !setup && readable && !meKnown && shown !== "guide" && (
              <MePicker api={api} t={t} onDone={() => setMeVersion((v) => v + 1)} />
            )}
            {capsule?.available && !setup && shown === "search" && readable && (
              <SearchPanel api={api} t={t} locale={locale} onOpen={(hit) => void openHit(hit)} />
            )}
            {capsule?.available && !setup && shown === "chats" && readable && (
              <div className={chat ? "viewer has-chat" : "viewer"}>
                <ChatList t={t} locale={locale} chats={chats} selected={chat?.id ?? null} filter={filter} onFilter={setFilter} onSelect={(c) => { setFocus(null); setChat(c); }} />
                {chat ? (
                  <ChatView key={`${chat.id}-${meVersion}-${generation}`} api={api} chat={chat} t={t} locale={locale} focus={focus} onBack={() => setChat(null)} />
                ) : (
                  <p className="muted pick">{t("pickChat")}</p>
                )}
              </div>
            )}
            {capsule?.available && !setup && shown === "guide" && (
              <>
                <p className="where">
                  {t("capsuleAt")} <span className="path">{capsule.path}</span>{" "}
                  <button className="link" disabled={running} onClick={() => setChanging(true)}>{t("changeCapsule")}</button>
                </p>
                <Guide
                  t={t}
                  capsule={capsule}
                  busy={running}
                  onTick={(step, done) => void act(() => api.tick(step, done))}
                  onChooseFiles={() => setPicking(true)}
                  onExport={(target) => void act(() => api.exportCopy(target))}
                />
                <p className="row">
                  <button className="button secondary" disabled={running} onClick={() => void act(api.check)}>{t("checkCapsule")}</button>
                  <span className="muted">{t("checkText")}</span>
                </p>
              </>
            )}
            {picking && (
              <FilePicker
                t={t}
                load={load}
                onClose={() => setPicking(false)}
                onImport={(paths) => {
                  setPicking(false);
                  void act(() => api.importFiles(paths));
                }}
              />
            )}
          </>
        )
      )}
      <footer className="muted">{t("unencrypted")}</footer>
    </main>
  );
}

function JobBanner({ job, t }: { job: Job; t: ReturnType<typeof translator> }) {
  if (job.state === "idle") {
    return null;
  }
  const text =
    job.state === "failed"
      ? t("failed", { error: job.error ?? "" })
      : job.state === "done" && job.alreadyPresent
        ? t("already_import")
        : t(`${job.state}_${job.kind}` as Key);
  return <p className={`banner ${job.state}`} role="status">{text}</p>;
}
