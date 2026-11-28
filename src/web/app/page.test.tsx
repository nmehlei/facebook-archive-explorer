import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import Page from "./page";

const json = (body: unknown) => Promise.resolve(new Response(JSON.stringify(body), { status: 200, headers: { "Content-Type": "application/json" } }));
let generation = 1;
const calls: string[] = [];

const report = { chats: 1, messages: 1, messagesPerYear: {}, first: null, last: null, attachments: 0, missingAttachments: 0, remoteReferences: 0, unreadableFiles: 0, skippedRecords: 0, skippedEntries: 0, htmlImports: 0, unreadImports: 0, imports: [] };
const chat = { id: 1, title: "Crew", source: "regular", messageCount: 1, firstMs: 1000, lastMs: 1000, lastPreview: "hi" };
const message = { id: 5, ts: 1000, sender: "Ann", mine: false, text: "hello there", type: null, unsent: false, callSeconds: null, share: null, reactions: [], attachments: [] };

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
  window.sessionStorage.setItem("token", "t");
  calls.length = 0;
  vi.stubGlobal("fetch", vi.fn((url: string) => {
    calls.push(url);
    if (url.startsWith("/api/state")) {
      return json({ suggested: "/x", capsule: { path: "/c", available: true, imports: 1, report, steps: [], copiedUtc: null, copiedTo: null, generation }, job: { kind: "none", state: "idle", error: null, alreadyPresent: false } });
    }
    if (url.startsWith("/api/chats?") || url === "/api/chats") return json([chat]);
    if (url.includes("/messages")) return json({ items: [message], hasMoreBefore: false, hasMoreAfter: false });
    if (url.includes("/timeline")) return json([]);
    if (url === "/api/me") return json({ name: "Me" });
    return json({});
  }));
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  window.sessionStorage.clear();
});

describe("page", () => {
  it("closes the open chat when the capsule changes, because its ids are not valid any more", async () => {
    render(<Page />);
    fireEvent.click(await screen.findByText("Crew"));
    await screen.findByText("hello there");

    generation = 2; // e.g. an import or "re-read" finished
    await act(async () => {
      vi.advanceTimersByTime(5000);
    });

    await waitFor(() => expect(screen.queryByText("hello there")).toBeNull());
    expect(screen.getByText("Choose a chat.")).toBeTruthy();
  });
});
