import type { Listing, State, StepId } from "./types";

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

  return {
    state: () => call<State>("/api/state"),
    choose: (path: string) => call("/api/capsule", "POST", { path }),
    tick: (step: StepId, done: boolean) => call("/api/guide", "PUT", { step, done }),
    browse: (dir: string | null) => call<Listing>(`/api/browse${dir ? `?dir=${encodeURIComponent(dir)}` : ""}`),
    importFiles: (paths: string[]) => call("/api/import", "POST", { paths }),
    exportCopy: (target: string) => call("/api/export", "POST", { target }),
    check: () => call("/api/check", "POST"),
  };
}

export type Client = ReturnType<typeof client>;
