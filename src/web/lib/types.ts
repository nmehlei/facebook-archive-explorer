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
