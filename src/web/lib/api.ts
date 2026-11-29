import type { ChatSummary, Listing, MediaItem, Message, Page, Preferences, SearchFilters, SearchHit, State, StepId, TimelineDay } from "./types";

export class Unauthorized extends Error {}

const KEY = "token";

/** The start link carries the token; keep it for this tab and take it out of the address bar. */
export function takeToken(): string | null {
  const fromLink = new URLSearchParams(window.location.search).get(KEY);
  if (fromLink) {
    window.sessionStorage.setItem(KEY, fromLink);
    window.history.replaceState(null, "", window.location.pathname);
  }
  return window.sessionStorage.getItem(KEY);
}

export function searchQuery(filters: SearchFilters, offset: number): string {
  const query = new URLSearchParams({ q: filters.q });
  for (const key of ["mine", "from", "to", "media"] as const) {
    if (filters[key] !== undefined) {
      query.set(key, String(filters[key]));
    }
  }
  query.set("offset", String(offset));
  return query.toString();
}

export function client(token: string) {
  async function call<T>(path: string, method = "GET", body?: unknown): Promise<T> {
    const response = await fetch(path, {
      method,
      headers: { "X-Token": token, ...(body === undefined ? {} : { "Content-Type": "application/json" }) },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    if (response.status === 401) {
      throw new Unauthorized();
    }
    const result = (await response.json().catch(() => ({}))) as T & { error?: string };
    if (!response.ok) {
      throw new Error(result.error ?? response.statusText);
    }
    return result;
  }

  /** Media needs the token, which an <img> cannot send: fetch it and show it from a local blob. */
  const blobs = new Map<string, Promise<string>>();
  function media(url: string): Promise<string> {
    let blob = blobs.get(url);
    if (!blob) {
      blob = fetch(url, { headers: { "X-Token": token } }).then(async (response) => {
        if (!response.ok) {
          throw new Error(response.statusText);
        }
        return URL.createObjectURL(await response.blob());
      });
      blob.catch(() => blobs.delete(url));
      blobs.set(url, blob);
    }
    return blob;
  }

  async function save(url: string, name: string) {
    const link = document.createElement("a");
    link.href = await media(url);
    link.download = name;
    link.click();
  }

  return {
    state: () => call<State>("/api/state"),
    choose: (path: string) => call("/api/capsule", "POST", { path }),
    tick: (step: StepId, done: boolean) => call("/api/guide", "PUT", { step, done }),
    browse: (dir: string | null) => call<Listing>(`/api/browse${dir ? `?dir=${encodeURIComponent(dir)}` : ""}`),
    importFiles: (paths: string[]) => call("/api/import", "POST", { paths }),
    exportCopy: (target: string) => call("/api/export", "POST", { target }),
    check: () => call("/api/check", "POST"),
    addKit: (path: string) => call("/api/kit", "POST", { path }),
    chats: (filter: string) => call<ChatSummary[]>(`/api/chats${filter ? `?q=${encodeURIComponent(filter)}` : ""}`),
    messages: (chat: number, where: { before?: number; after?: number; around?: number; aroundTs?: number }) => {
      const query = Object.entries(where).map(([k, v]) => `${k}=${v}`).join("&");
      return call<Page<Message>>(`/api/chats/${chat}/messages${query ? `?${query}` : ""}`);
    },
    chatSearch: (chat: number, q: string) => call<{ id: number; ts: number }[]>(`/api/chats/${chat}/search?q=${encodeURIComponent(q)}`),
    timeline: (chat: number) => call<TimelineDay[]>(`/api/chats/${chat}/timeline?tz=${-new Date().getTimezoneOffset()}`),
    mediaList: (chat: number, offset: number) => call<{ items: MediaItem[]; total: number }>(`/api/chats/${chat}/media?offset=${offset}`),
    search: (filters: SearchFilters, offset: number) => call<{ hits: SearchHit[]; total: number }>(`/api/search?${searchQuery(filters, offset)}`),
    people: () => call<string[]>("/api/people"),
    me: () => call<{ name: string | null; picture: string | null }>("/api/me"),
    preferences: () => call<Partial<Preferences>>("/api/preferences"),
    savePreferences: (preferences: Preferences) => call("/api/preferences", "PUT", preferences),
    setMe: (name: string) => call("/api/me", "PUT", { name }),
    media,
    save,
  };
}

export type Client = ReturnType<typeof client>;
