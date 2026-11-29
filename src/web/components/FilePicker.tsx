"use client";

import { useEffect, useState } from "react";
import type { Translate } from "@/lib/i18n";
import type { Listing } from "@/lib/types";

interface Props {
  t: Translate;
  load: (dir: string | null) => Promise<Listing>;
  onImport: (paths: string[]) => void;
  onClose: () => void;
  /** Exactly one file, with words of its own; otherwise any number of files, or a folder. */
  single?: { title: string; hint: string };
}

const size = (bytes: number) =>
  bytes >= 1e9 ? `${(bytes / 1e9).toFixed(1)} GB` : bytes >= 1e6 ? `${(bytes / 1e6).toFixed(1)} MB` : `${Math.ceil(bytes / 1e3)} kB`;

/** A web page cannot hand the server a local path, so the server lists folders and ZIP files for us. */
export function FilePicker({ t, load, onImport, onClose, single }: Props) {
  const [dir, setDir] = useState<string | null>(null);
  const [listing, setListing] = useState<Listing | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [selected, setSelected] = useState<string[]>([]);

  useEffect(() => {
    let stale = false;
    load(dir).then(
      (result) => {
        if (!stale) {
          setListing(result);
          setError(null);
        }
      },
      (problem: Error) => !stale && setError(problem.message),
    );
    return () => {
      stale = true;
    };
  }, [dir, load]);

  const toggle = (path: string) =>
    setSelected((now) => (now.includes(path) ? now.filter((p) => p !== path) : single ? [path] : [...now, path]));

  return (
    <div className="overlay">
      <div className="dialog" role="dialog" aria-modal="true" aria-label={single?.title ?? t("pickerTitle")}>
        <h2>{single?.title ?? t("pickerTitle")}</h2>
        <p className="muted">{single?.hint ?? t("pickerHint")}</p>
        <div className="row">
          <button className="button secondary" disabled={!listing?.parent} onClick={() => setDir(listing!.parent)}>
            ↑ {t("up")}
          </button>
          <span className="path">{listing?.dir}</span>
        </div>
        {error && <p className="warning">{error}</p>}
        <ul className="files">
          {listing?.entries.map((entry) => (
            <li key={entry.path}>
              {entry.folder ? (
                <button className="link" onClick={() => setDir(entry.path)}>📁 {entry.name}</button>
              ) : (
                <label>
                  <input type="checkbox" checked={selected.includes(entry.path)} onChange={() => toggle(entry.path)} />
                  <span>{entry.name}</span>
                  <span className="muted">{size(entry.bytes)}</span>
                </label>
              )}
            </li>
          ))}
          {listing?.entries.length === 0 && <li className="muted">{t("emptyFolder")}</li>}
        </ul>
        <div className="row end">
          {!single && <button className="link" disabled={!listing} onClick={() => onImport([listing!.dir])}>{t("addFolder")}</button>}
          <span className="spacer" />
          <span className="muted">{t("selected", { count: selected.length })}</span>
          <button className="button secondary" onClick={onClose}>{t("cancel")}</button>
          <button className="button" disabled={selected.length === 0} onClick={() => onImport(selected)}>{t("add")}</button>
        </div>
      </div>
    </div>
  );
}
