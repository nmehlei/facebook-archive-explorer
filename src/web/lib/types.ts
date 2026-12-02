import type { Locale } from "./i18n";

export type StepId = "request-regular" | "request-e2ee" | "save-files" | "add-files" | "check-report" | "second-copy";

export interface Step {
  id: StepId;
  done: boolean;
  automatic: boolean;
}

export interface ImportSummary {
  id: string;
  kind: "regular" | "e2ee" | "mixed" | "html" | "unread";
  chats: number;
  messages: number;
  first: string | null;
  last: string | null;
}

export interface ImportReport {
  chats: number;
  messages: number;
  messagesPerYear: Record<string, number>;
  first: string | null;
  last: string | null;
  attachments: number;
  missingAttachments: number;
  remoteReferences: number;
  unreadableFiles: number;
  skippedRecords: number;
  skippedEntries: number;
  htmlImports: number;
  unreadImports: number;
  imports: ImportSummary[];
}

export interface Capsule {
  path: string;
  available: boolean;
  imports: number;
  report: ImportReport | null;
  steps: Step[];
  copiedUtc: string | null;
  copiedTo: string | null;
  generation: number;
}

export interface Job {
  kind: "none" | "import" | "export" | "check";
  state: "idle" | "running" | "done" | "failed";
  error: string | null;
  alreadyPresent: boolean;
}

export interface State {
  suggested: string;
  capsule: Capsule | null;
  job: Job;
}

export interface Listing {
  dir: string;
  parent: string | null;
  entries: { name: string; path: string; folder: boolean; bytes: number }[];
}

export interface ChatSummary {
  id: number;
  title: string;
  source: string;
  messageCount: number;
  firstMs: number | null;
  lastMs: number | null;
  lastPreview: string | null;
  isGroup: boolean;
  participantCount: number;
  /** What the generated picture is made from. */
  avatarSeed: string;
  lastNotice: "attachment" | "link" | null;
}

export interface Attachment {
  kind: string;
  ref: string;
  url: string | null;
  bytes: number;
  remote: boolean;
}

export interface Message {
  id: number;
  ts: number;
  sender: string;
  mine: boolean;
  text: string | null;
  type: string | null;
  unsent: boolean;
  callSeconds: number | null;
  share: { link: string | null; text: string | null } | null;
  reactions: { actor: string; emoji: string }[];
  attachments: Attachment[];
  /** Facebook's own words for a file or link it did not keep; the text is left out then. */
  notice: "attachment" | "link" | null;
}

export interface Page<T> {
  items: T[];
  hasMoreBefore: boolean;
  hasMoreAfter: boolean;
}

export interface SearchFilters {
  q: string;
  mine?: boolean;
  from?: number;
  to?: number;
  media?: boolean;
}

export interface SearchHit {
  chatId: number;
  chatTitle: string;
  messageId: number;
  ts: number;
  sender: string;
  snippet: string;
}

export interface TimelineDay {
  day: string;
  count: number;
}

export interface MediaItem {
  messageId: number;
  ts: number;
  kind: string;
  url: string;
  bytes: number;
}

export interface Preferences {
  theme: "auto" | "light" | "dark";
  /** null: as the browser. */
  language: Locale | null;
  dates: "auto" | "de-DE" | "en-GB" | "en-US";
  design: "modern" | "retro";
}
