"use client";

import { useEffect, useState } from "react";

const COLOURS = ["#0F7B6C", "#7A4EC3", "#C8472B", "#2B7A9E", "#A0537E", "#5B7F2B", "#9A5C0F", "#4457A8"];

function colourOf(name: string): string {
  let hash = 0;
  for (const ch of name) {
    hash = (hash * 31 + (ch.codePointAt(0) ?? 0)) >>> 0;
  }
  return COLOURS[hash % COLOURS.length]!;
}

/** First letters of the first two words; whole characters, so an emoji is not cut in half. */
export function initialsOf(name: string): string {
  const words = name.trim().split(/\s+/).filter(Boolean);
  const letters = words.slice(0, 2).map((w) => Array.from(w)[0]!.toUpperCase());
  return letters.join("") || "?";
}

interface Props {
  name: string;
  group?: boolean;
  size?: number;
  /** A picture in the capsule. A download holds only the owner's own; everyone else gets initials. */
  src?: string | null;
  load?: (url: string) => Promise<string>;
}

/** A round picture, or initials; a group shows two heads. */
export function Avatar({ name, group = false, size = 48, src, load }: Props) {
  const [picture, setPicture] = useState<{ src: string; blob: string } | null>(null);
  useEffect(() => {
    if (!src || !load) {
      return;
    }
    let live = true;
    load(src).then((blob) => live && setPicture({ src, blob }), () => undefined);
    return () => {
      live = false;
    };
  }, [src, load]);
  if (src && picture?.src === src) {
    return (
      <span className="avatar" style={{ width: size, height: size }} aria-hidden="true">
        <img src={picture.blob} alt="" />
      </span>
    );
  }
  return (
    <span className="avatar" style={{ width: size, height: size, background: colourOf(name), fontSize: size * 0.4 }} aria-hidden="true">
      {group ? (
        <svg viewBox="0 0 24 24" width={size * 0.58} height={size * 0.58} fill="currentColor">
          <circle cx="8.5" cy="8" r="3.2" />
          <circle cx="16.5" cy="9" r="2.6" opacity="0.8" />
          <path d="M2.5 19c0-3.3 2.7-5.5 6-5.5s6 2.2 6 5.5z" />
          <path d="M15 14c3 0 6.5 1.6 6.5 5H16c0-2-.4-3.6-1-5z" opacity="0.8" />
        </svg>
      ) : (
        initialsOf(name)
      )}
    </span>
  );
}
