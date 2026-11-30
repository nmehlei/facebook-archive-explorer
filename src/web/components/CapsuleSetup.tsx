"use client";

import { useState } from "react";
import type { Translate } from "@/lib/i18n";

interface Props {
  t: Translate;
  initial: string;
  missing: string | null;
  busy: boolean;
  onChoose: (path: string) => void;
  onCancel?: () => void;
}

export function CapsuleSetup({ t, initial, missing, busy, onChoose, onCancel }: Props) {
  const [path, setPath] = useState(initial);
  return (
    <section className="card">
      <h2>{t("setupTitle")}</h2>
      {missing && <p className="warning">{t("setupMissing", { path: missing })}</p>}
      <p>{t("setupText")}</p>
      <form
        className="row"
        onSubmit={(event) => {
          event.preventDefault();
          onChoose(path.trim());
        }}
      >
        <input aria-label={t("capsuleFolder")} value={path} onChange={(event) => setPath(event.target.value)} spellCheck={false} />
        <button className="button" disabled={busy || path.trim() === ""}>{t("useFolder")}</button>
        {onCancel && <button type="button" className="button secondary" onClick={onCancel}>{t("cancel")}</button>}
      </form>
    </section>
  );
}
