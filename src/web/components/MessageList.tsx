"use client";

import { useEffect, useState } from "react";
import { emojify, isEmojiOnly, legacyEmoji } from "@/lib/emoji";
import { formatDay, formatDuration, formatTime, rowsOf } from "@/lib/format";
import type { Key, Translate } from "@/lib/i18n";
import type { Attachment, Message as MessageData } from "@/lib/types";
import { AVATAR_SIZE, useDesign } from "@/lib/design";
import { Avatar } from "./Avatar";
import { hueOf } from "@/lib/avatar";

interface Props {
  t: Translate;
  locale: string;
  messages: MessageData[];
  loadMedia: (url: string) => Promise<string>;
  onSave?: (url: string, name: string) => void;
  highlight?: number | null;
  /** A group chat; otherwise told from who speaks in the messages on screen. */
  group?: boolean;
}

export function MessageList({ t, locale, messages, loadMedia, onSave, highlight, group }: Props) {
  const design = useDesign();
  const grouped = group || new Set(messages.map((m) => m.sender)).size > 2;
  return (
    <ol className="messages">
      {rowsOf(messages).map((row) => {
        if (row.kind === "day") {
          return <li key={row.key} className="day"><span>{formatDay(row.ts, locale)}</span></li>;
        }
        const first = row.messages[0]!;
        const name = first.mine ? t("me") : legacyEmoji(first.sender);
        return (
          <li key={row.key} className={`turn ${first.mine ? "mine" : "theirs"}`}>
            <Avatar seed={first.sender} size={AVATAR_SIZE[design]} />
            <div className="body">
              <div className="head">
                <span className="sender" style={grouped && !first.mine ? ({ "--hue": hueOf(first.sender) } as React.CSSProperties) : undefined}>{name}</span>
                <span className="time">{formatTime(first.ts, locale)}</span>
              </div>
              {row.messages.map((message, i) => (
                <Message key={message.id} t={t} locale={locale} message={message} later={i > 0} loadMedia={loadMedia} onSave={onSave} marked={message.id === highlight} />
              ))}
            </div>
          </li>
        );
      })}
    </ol>
  );
}

function Message({ t, locale, message, later, loadMedia, onSave, marked }: Omit<Props, "messages" | "highlight" | "group"> & { message: MessageData; later: boolean; marked: boolean }) {
  const text = message.text ? emojify(message.text) : "";
  const jumbo = message.attachments.length === 0 && !message.share && !message.unsent && isEmojiOnly(text);
  return (
    <div className={`msg${marked ? " marked" : ""}${jumbo ? " jumbo" : ""}`} data-id={message.id}>
      {message.unsent && <div className="note">{t("unsent")}</div>}
      {message.callSeconds !== null && <div className="note">{t("call", { duration: formatDuration(message.callSeconds) })}</div>}
      {message.notice && message.attachments.length === 0 && !message.share && (
        <div className="notice">
          <span className="notice-icon" aria-hidden="true">{message.notice === "link" ? "🔗" : "📎"}</span>
          <div>
            <div className="notice-title">{t(message.notice === "link" ? "noticeLink" : "noticeAttachment")}</div>
            <div className="muted">{t("noticeGone")}</div>
          </div>
        </div>
      )}
      {message.attachments.map((attachment, i) => (
        <AttachmentView key={i} t={t} attachment={attachment} loadMedia={loadMedia} onSave={onSave} />
      ))}
      {message.share && (
        <div className="share">
          <div className="muted">🔗 {t("sharedLink")}</div>
          {message.share.link && <div className="path">{message.share.link}</div>}
          {message.share.text && <div>{legacyEmoji(message.share.text)}</div>}
        </div>
      )}
      {text && <div className="text">{text}</div>}
      {message.reactions.length > 0 && (
        <div className="reactions">
          {message.reactions.map((r, i) => <span key={i} title={r.actor}>{legacyEmoji(r.emoji)}</span>)}
        </div>
      )}
      {later && <span className="time">{formatTime(message.ts, locale)}</span>}
    </div>
  );
}

function AttachmentView({ t, attachment, loadMedia, onSave }: {
  t: Translate; attachment: Attachment; loadMedia: (url: string) => Promise<string>; onSave?: (url: string, name: string) => void;
}) {
  if (attachment.remote) {
    return <div className="att missing"><div>{t("remoteSaved")}</div><div className="path">{attachment.ref}</div></div>;
  }
  if (attachment.url === null) {
    return <div className="att missing">{t("fileMissing")}</div>;
  }
  const url = attachment.url;
  switch (attachment.kind) {
    case "photo":
    case "gif":
    case "sticker":
      return <Picture url={url} loadMedia={loadMedia} sticker={attachment.kind === "sticker"} />;
    case "video":
    case "audio":
      return <Player t={t} kind={attachment.kind} url={url} loadMedia={loadMedia} />;
    default:
      return (
        <button className="att file" onClick={() => onSave?.(url, attachment.ref.split("/").pop() || "file")}>
          {t("saveFile")}: {attachment.ref.split("/").pop()}
        </button>
      );
  }
}

function useMedia(url: string, load: (url: string) => Promise<string>, enabled: boolean) {
  const [src, setSrc] = useState<string | null>(null);
  useEffect(() => {
    if (!enabled) {
      return;
    }
    let live = true;
    load(url).then((blob) => live && setSrc(blob), () => undefined);
    return () => {
      live = false;
    };
  }, [url, load, enabled]);
  return src;
}

function Picture({ url, loadMedia, sticker }: { url: string; loadMedia: (url: string) => Promise<string>; sticker: boolean }) {
  const src = useMedia(url, loadMedia, true);
  return src ? <img className={sticker ? "att sticker" : "att picture"} src={src} alt="" /> : <div className="att placeholder" />;
}

/** Videos and sounds can be large: loaded only when asked for. */
function Player({ t, kind, url, loadMedia }: { t: Translate; kind: "video" | "audio"; url: string; loadMedia: (url: string) => Promise<string> }) {
  const [wanted, setWanted] = useState(false);
  const src = useMedia(url, loadMedia, wanted);
  if (!wanted) {
    return <button className="att file" onClick={() => setWanted(true)}>{t("loadMedia", { kind: t(`kind_${kind}` as Key) })}</button>;
  }
  if (!src) {
    return <div className="att placeholder" />;
  }
  return kind === "video" ? <video className="att picture" src={src} controls /> : <audio className="att" src={src} controls />;
}
