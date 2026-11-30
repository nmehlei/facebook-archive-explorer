"use client";

import { useState, type ReactNode } from "react";
import { Report } from "./Report";
import type { Key, Translate } from "@/lib/i18n";
import type { Capsule, StepId } from "@/lib/types";

interface Props {
  t: Translate;
  locale: string;
  capsule: Capsule;
  busy: boolean;
  onTick: (step: StepId, done: boolean) => void;
  onChooseFiles: () => void;
  onExport: (target: string) => void;
}

const titles: Record<StepId, Key> = {
  "request-regular": "s1Title",
  "request-e2ee": "s2Title",
  "save-files": "s3Title",
  "add-files": "s4Title",
  "check-report": "s5Title",
  "second-copy": "s6Title",
};

function External({ href, children }: { href: string; children: ReactNode }) {
  return (
    <a className="button secondary" href={href} target="_blank" rel="noreferrer">
      {children} ↗
    </a>
  );
}

export function Guide({ t, locale, capsule, busy, onTick, onChooseFiles, onExport }: Props) {
  const [target, setTarget] = useState("");
  const report = capsule.report;

  const body: Record<StepId, ReactNode> = {
    "request-regular": (
      <>
        <External href="https://accountscenter.facebook.com/">{t("s1Open")}</External>
        <p>{t("s1Path")}</p>
        <p><strong>{t("s1Settings")}</strong></p>
        <p>{t("s1Wait")}</p>
        <p className="muted">{t("unverified")}</p>
      </>
    ),
    "request-e2ee": (
      <>
        <p>{t("s2Why")}</p>
        <External href="https://www.messenger.com/">{t("s2Open")}</External>
        <p>{t("s2Path")}</p>
        <p>{t("s2None")}</p>
        <p className="muted">{t("unverified")}</p>
      </>
    ),
    "save-files": (
      <>
        <p><strong>{t("s3Expire")}</strong></p>
        <p>{t("s3Keep")}</p>
        <p>{t("s3Safari")}</p>
        <p className="muted">{t("unverified")}</p>
      </>
    ),
    "add-files": (
      <>
        <p>{t("s4Text")}</p>
        <button className="button" disabled={busy} onClick={onChooseFiles}>{t("chooseFiles")}</button>
      </>
    ),
    "check-report": (
      <>
        <p>{t("s5Text")}</p>
        {report && capsule.imports > 0 ? <Report t={t} locale={locale} report={report} /> : <p className="muted">{t("s5Empty")}</p>}
      </>
    ),
    "second-copy": (
      <>
        <p>{t("s6Text")}</p>
        <form
          className="row"
          onSubmit={(event) => {
            event.preventDefault();
            onExport(target.trim());
          }}
        >
          <input
            aria-label={t("copyTarget")}
            placeholder={t("copyTarget")}
            value={target}
            onChange={(event) => setTarget(event.target.value)}
            spellCheck={false}
          />
          <button className="button" disabled={busy || capsule.imports === 0 || target.trim() === ""}>{t("makeCopy")}</button>
        </form>
        {capsule.copiedUtc && (
          <p className="muted">{t("lastCopy", { date: capsule.copiedUtc.slice(0, 10), path: capsule.copiedTo ?? "" })}</p>
        )}
        {capsule.copiedUtc && !capsule.steps.find((s) => s.id === "second-copy")?.done && (
          <p className="warning">{t("staleCopy")}</p>
        )}
      </>
    ),
  };

  // the first open step is expanded; the others can be opened by hand
  const current = capsule.steps.find((s) => !s.done)?.id;

  return (
    <ol className="steps">
      {capsule.steps.map((step, index) => (
        <li key={step.id} data-step={step.id} data-done={step.done}>
          <details open={step.id === current || undefined}>
            <summary>
              <span className="number" aria-hidden="true">{step.done ? "✓" : index + 1}</span>
              <span className="title">{t(titles[step.id])}</span>
              <span className="state">{t(step.done ? "stepDone" : "stepOpen")}</span>
            </summary>
            <div className="content">
              {body[step.id]}
              {!step.automatic && (step.id !== "check-report" || capsule.imports > 0) && (
                <label className="tick">
                  <input
                    type="checkbox"
                    checked={step.done}
                    disabled={busy}
                    onChange={(event) => onTick(step.id, event.target.checked)}
                  />
                  {t("tick")}
                </label>
              )}
            </div>
          </details>
        </li>
      ))}
    </ol>
  );
}
