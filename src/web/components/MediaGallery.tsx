"use client";

import { useEffect, useState } from "react";
import type { Client } from "@/lib/api";
import type { Translate } from "@/lib/i18n";
import type { MediaItem } from "@/lib/types";
import { MediaViewer } from "./MediaViewer";

export function MediaGallery({ api, t, chatId, onClose }: {
  api: Pick<Client, "mediaList" | "media">; t: Translate; chatId: number; onClose: () => void;
}) {
  const [items, setItems] = useState<MediaItem[]>([]);
  const [total, setTotal] = useState(0);
  const [open, setOpen] = useState<number | null>(null);

  useEffect(() => {
    let live = true;
    api.mediaList(chatId, 0).then((page) => {
      if (live) {
        setItems(page.items);
        setTotal(page.total);
      }
    }, () => undefined);
    return () => {
      live = false;
    };
  }, [api, chatId]);

  async function more() {
    const page = await api.mediaList(chatId, items.length);
    setItems((current) => [...current, ...page.items]);
    setTotal(page.total);
  }

  return (
    <div className="gallery">
      <div className="row">
        <h3>{t("gallery")}</h3>
        <span className="spacer" />
        <button className="link" onClick={onClose}>{t("close")}</button>
      </div>
      {total === 0 && <p className="muted">{t("galleryEmpty")}</p>}
      <div className="grid">
        {items.map((item, i) => (
          <button key={`${item.messageId}-${item.url}`} className="thumb" onClick={() => setOpen(i)}>
            <Thumb item={item} loadMedia={api.media} />
          </button>
        ))}
      </div>
      {items.length < total && <button className="button secondary" onClick={() => void more()}>{t("showMore")}</button>}
      {open !== null && <MediaViewer t={t} items={items} index={open} loadMedia={api.media} onClose={() => setOpen(null)} />}
    </div>
  );
}

function Thumb({ item, loadMedia }: { item: MediaItem; loadMedia: (url: string) => Promise<string> }) {
  const [src, setSrc] = useState<string | null>(null);
  const isImage = item.kind !== "video";
  useEffect(() => {
    if (!isImage) {
      return;
    }
    let live = true;
    loadMedia(item.url).then((s) => live && setSrc(s), () => undefined);
    return () => {
      live = false;
    };
  }, [item.url, isImage, loadMedia]);
  return isImage ? (src ? <img src={src} alt="" /> : <span className="placeholder" />) : <span className="video-icon">▶</span>;
}
