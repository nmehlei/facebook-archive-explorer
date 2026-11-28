"use client";

import { useEffect, useState } from "react";
import type { Translate } from "@/lib/i18n";
import type { MediaItem } from "@/lib/types";

interface Props {
  t: Translate;
  items: MediaItem[];
  index: number;
  loadMedia: (url: string) => Promise<string>;
  onClose: () => void;
}

export function MediaViewer({ t, items, index, loadMedia, onClose }: Props) {
  const [at, setAt] = useState(index);
  const [shown, setShown] = useState<{ url: string; src: string } | null>(null);
  const item = items[at];

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        onClose();
      } else if (e.key === "ArrowRight") {
        setAt((i) => Math.min(i + 1, items.length - 1));
      } else if (e.key === "ArrowLeft") {
        setAt((i) => Math.max(i - 1, 0));
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [items.length, onClose]);

  useEffect(() => {
    if (!item) {
      return;
    }
    let live = true;
    loadMedia(item.url).then((src) => live && setShown({ url: item.url, src }), () => undefined);
    return () => {
      live = false;
    };
  }, [item, loadMedia]);

  if (!item) {
    return null;
  }
  const src = shown?.url === item.url ? shown.src : null;
  return (
    <div className="overlay viewer-overlay" role="dialog" aria-modal="true" onClick={onClose}>
      <button className="button secondary close" onClick={onClose}>{t("close")}</button>
      <div className="stage" onClick={(e) => e.stopPropagation()}>
        {src && (item.kind === "video" ? <video src={src} controls autoPlay /> : <img src={src} alt="" />)}
      </div>
      <div className="muted counter">{at + 1} / {items.length}</div>
    </div>
  );
}
