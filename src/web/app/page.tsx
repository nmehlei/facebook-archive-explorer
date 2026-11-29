"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { Avatar } from "@/components/Avatar";
import { Logo } from "@/components/Logo";
import { SettingsDialog } from "@/components/SettingsDialog";
import { CapsuleSetup } from "@/components/CapsuleSetup";
import { ChatList } from "@/components/ChatList";
import { ChatView, type Focus } from "@/components/ChatView";
import { MePicker } from "@/components/MePicker";
import { SearchPanel } from "@/components/SearchPanel";
import { FilePicker } from "@/components/FilePicker";
import { Guide } from "@/components/Guide";
import { KitCard } from "@/components/KitCard";
import { dateLocale } from "@/lib/dates";
import { DesignContext } from "@/lib/design";
import { client, takeToken, Unauthorized, type Client } from "@/lib/api";
import { translator, type Key, type Locale } from "@/lib/i18n";
import type { ChatSummary, Job, Preferences, SearchHit, State } from "@/lib/types";

const DEFAULTS: Preferences = { theme: "auto", language: null, dates: "auto", design: "modern" };

export default function Page() {
  const [browserLocale, setBrowserLocale] = useState("en-GB");
  const [preferences, setPreferences] = useState<Preferences>(DEFAULTS);
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [myPicture, setMyPicture] = useState<{ name: string; src: string } | null>(null);
  const [api, setApi] = useState<Client | null>(null);
  const [state, setState] = useState<State | null>(null);
  const [problem, setProblem] = useState<"noToken" | "unreachable" | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [picking, setPicking] = useState<"download" | "kit" | null>(null);
  const [changing, setChanging] = useState(false);
  const [tab, setTab] = useState<"chats" | "search" | "guide" | null>(null);
  const [focus, setFocus] = useState<Focus | null>(null);
  const [meKnown, setMeKnown] = useState(true);
  const [meVersion, setMeVersion] = useState(0);
  const [chats, setChats] = useState<ChatSummary[]>([]);
  const [filter, setFilter] = useState("");
  const [chat, setChat] = useState<ChatSummary | null>(null);
  const locale: Locale = preferences.language ?? (browserLocale.startsWith("de") ? "de" : "en");
  const dates = dateLocale(preferences.dates, browserLocale);
  const t = useMemo(() => translator(locale), [locale]);
  const closeSettings = useCallback(() => setSettingsOpen(false), []);

  useEffect(() => {
    // the page is a static export: language and token are only known in the browser
    /* eslint-disable react-hooks/set-state-in-effect */
    setBrowserLocale(navigator.language || "en-GB");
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

  useEffect(() => {
    document.documentElement.dataset.design = preferences.design;
  }, [preferences.design]);

  useEffect(() => {
    if (preferences.theme === "auto") {
      delete document.documentElement.dataset.theme;
    } else {
      document.documentElement.dataset.theme = preferences.theme;
    }
  }, [preferences.theme]);

  useEffect(() => {
    // kept by the program: it runs on a new port at every start, so the browser would forget them
    api?.preferences().then((saved) => setPreferences({ ...DEFAULTS, ...saved }), () => undefined);
  }, [api]);

  function changePreferences(next: Preferences) {
    setPreferences(next);
    api?.savePreferences(next).catch((e: Error) => setError(e.message));
  }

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
    api.me().then((me) => {
      if (live) {
        setMeKnown(me.name !== null);
        setMyPicture(me.name && me.picture ? { name: me.name, src: me.picture } : null);
      }
    }, () => undefined);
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
    if (!api || !readable || running || setup) {
      return;
    }
    let live = true;
    api.chats(filter).then((list) => live && setChats(list), () => undefined);
    return () => {
      live = false;
    };
  }, [api, readable, running, setup, filter, imports]);

  const shell = !problem && state !== null && api !== null && !!capsule?.available && !setup && readable;
  const pane = shell && shown === "chats" && !chat ? "list" : "main";
  const gear = (
      <button className="gear" aria-label={t("settings")} title={t("settings")} onClick={() => setSettingsOpen(true)}>
        <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <circle cx="12" cy="12" r="3" />
          <path d="M19.4 15a1.7 1.7 0 0 0 .34 1.88l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.7 1.7 0 0 0-1.88-.34 1.7 1.7 0 0 0-1.03 1.56V21a2 2 0 1 1-4 0v-.09A1.7 1.7 0 0 0 8.97 19.35a1.7 1.7 0 0 0-1.88.34l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.7 1.7 0 0 0 .34-1.88 1.7 1.7 0 0 0-1.56-1.03H3a2 2 0 1 1 0-4h.09A1.7 1.7 0 0 0 4.65 8.9a1.7 1.7 0 0 0-.34-1.88l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.7 1.7 0 0 0 1.88.34H9.1a1.7 1.7 0 0 0 1.03-1.56V3a2 2 0 1 1 4 0v.09a1.7 1.7 0 0 0 1.03 1.56 1.7 1.7 0 0 0 1.88-.34l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.7 1.7 0 0 0-.34 1.88v.08a1.7 1.7 0 0 0 1.56 1.03H21a2 2 0 1 1 0 4h-.09a1.7 1.7 0 0 0-1.51 1.03Z" />
        </svg>
      </button>
  );
  const me = api && myPicture && (
    <span className="me" title={t("you", { name: myPicture.name })}>
      <Avatar seed={myPicture.name} size={36} src={myPicture.src} load={api.media} />
    </span>
  );
  const notices = state && (
    <>
      {error && <p className="banner failed" role="alert">{t("failed", { error })}</p>}
      <JobBanner job={state.job} t={t} />
    </>
  );
  const guide = api && capsule?.available && (
    <>
      <p className="where">
        {t("capsuleAt")} <span className="path">{capsule.path}</span>{" "}
        <button className="link" disabled={running} onClick={() => setChanging(true)}>{t("changeCapsule")}</button>
      </p>
      <Guide
        t={t}
        locale={dates}
        capsule={capsule}
        busy={running}
        onTick={(step, done) => void act(() => api.tick(step, done))}
        onChooseFiles={() => setPicking("download")}
        onExport={(target) => void act(() => api.exportCopy(target))}
      />
      <KitCard t={t} kits={capsule.kits ?? []} busy={running} onAdd={() => setPicking("kit")} />
      <p className="row">
        <button className="button secondary" disabled={running} onClick={() => void act(api.check)}>{t("checkCapsule")}</button>
        <span className="muted">{t("checkText")}</span>
      </p>
    </>
  );

  return (
    <DesignContext.Provider value={preferences.design}>
      <main className={shell ? "shell" : undefined} data-pane={shell ? pane : undefined}>
        {shell && api && state ? (
          <>
            <aside className="side">
              <div className="brandrow">
                <div className="brand">
                  <Logo size={32} />
                  <h1>{t("appName")}</h1>
                </div>
                <div className="row">{me}{gear}</div>
              </div>
              <div className="tabs" role="tablist">
                <button role="tab" aria-selected={shown === "chats"} onClick={() => setTab("chats")}>{t("tabChats")}</button>
                <button role="tab" aria-selected={shown === "search"} onClick={() => setTab("search")}>{t("tabSearch")}</button>
                <button role="tab" aria-selected={shown === "guide"} onClick={() => setTab("guide")}>{t("tabGuide")}</button>
              </div>
              <ChatList t={t} locale={dates} chats={chats} selected={chat?.id ?? null} filter={filter} onFilter={setFilter} onSelect={(c) => { setFocus(null); setChat(c); setTab("chats"); }} />
              <footer className="muted">{t("unencrypted")}</footer>
            </aside>
            <section className="pane">
              {notices}
              {!meKnown && shown !== "guide" && <MePicker api={api} t={t} onDone={() => setMeVersion((v) => v + 1)} />}
              {shown === "search" && (
                <div className="stagepad">
                  <button className="link back" onClick={() => setTab("chats")}>← {t("tabChats")}</button>
                  <SearchPanel api={api} t={t} locale={dates} language={locale} onOpen={(hit) => void openHit(hit)} />
                </div>
              )}
              {shown === "chats" && (chat ? (
                <ChatView key={`${chat.id}-${meVersion}-${generation}`} api={api} chat={chat} t={t} locale={dates} language={locale} focus={focus} onBack={() => setChat(null)} />
              ) : (
                <p className="muted pick">{t("pickChat")}</p>
              ))}
              {shown === "guide" && (
                <div className="stagepad">
                  <button className="link back" onClick={() => setTab("chats")}>← {t("tabChats")}</button>
                  {guide}
                </div>
              )}
            </section>
          </>
        ) : (
          <>
            <header>
              <div className="brand">
                <Logo size={44} />
                <div>
                  <h1>{t("appName")}</h1>
                  <p className="muted">{t("tagline")}</p>
                </div>
              </div>
              <div className="row">{me}{gear}</div>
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
                  {notices}
                  {!setup && guide}
                </>
              )
            )}
            <footer className="muted">{t("unencrypted")}</footer>
          </>
        )}
        {picking && api && (
          <FilePicker
            key={picking}
            t={t}
            load={load}
            single={picking === "kit" ? { title: t("kitPickerTitle"), hint: t("kitPickerHint") } : undefined}
            onClose={() => setPicking(null)}
            onImport={(paths) => {
              setPicking(null);
              void act(() => (picking === "kit" ? api.addKit(paths[0]!) : api.importFiles(paths)));
            }}
          />
        )}
        {settingsOpen && (
          <SettingsDialog t={t} preferences={preferences} uiLocale={locale} browserLocale={browserLocale} onChange={changePreferences} onClose={closeSettings} />
        )}
      </main>
    </DesignContext.Provider>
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
