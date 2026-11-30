import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ChatView } from "./ChatView";
import { MePicker } from "./MePicker";
import { MediaViewer } from "./MediaViewer";
import { SearchPanel } from "./SearchPanel";
import { searchQuery } from "@/lib/api";
import { monthsOf, monthStart } from "@/lib/timeline";
import { translator } from "@/lib/i18n";
import type { ChatSummary } from "@/lib/types";

afterEach(cleanup);

const t = translator("en");
const chat: ChatSummary = { id: 7, title: "Crew", source: "regular", messageCount: 3, firstMs: 0, lastMs: 1, lastPreview: null, isGroup: false, participantCount: 2, avatarSeed: "Crew", lastNotice: null };

describe("timeline", () => {
  it("sums days into months and maps a month to its first local moment", () => {
    const months = monthsOf([{ day: "2024-01-01", count: 2 }, { day: "2024-01-30", count: 3 }, { day: "2024-02-02", count: 1 }]);

    expect(months).toEqual([{ month: "2024-01", count: 5 }, { month: "2024-02", count: 1 }]);
    expect(monthStart("2024-02")).toBe(new Date(2024, 1, 1).getTime());
  });
});

describe("search", () => {
  it("turns the filters into query parameters", () => {
    expect(searchQuery({ q: "köln & more", mine: true, from: 5, media: true }, 50))
      .toBe("q=k%C3%B6ln+%26+more&mine=true&from=5&media=true&offset=50");
    expect(searchQuery({ q: "x" }, 0)).toBe("q=x&offset=0");
  });

  it("sends what was typed and chosen, and shows highlighted snippets", async () => {
    const api = {
      search: vi.fn().mockResolvedValue({ total: 1, hits: [{ chatId: 7, chatTitle: "Crew", messageId: 3, ts: 1000, sender: "Ann", snippet: "a \u0001hit\u0002 here" }] }),
    };
    const onOpen = vi.fn();
    const { container } = render(<SearchPanel api={api as never} t={t} locale="en" onOpen={onOpen} />);

    fireEvent.change(screen.getByRole("searchbox"), { target: { value: "hit" } });
    fireEvent.change(screen.getByLabelText(t("searchWho")), { target: { value: "mine" } });
    fireEvent.click(screen.getByLabelText(t("searchMedia")));
    fireEvent.click(screen.getByText(t("search")));

    await waitFor(() => expect(container.querySelector("mark")).not.toBeNull());
    expect(api.search).toHaveBeenCalledWith({ q: "hit", mine: true, media: true }, 0);
    expect(container.querySelector("mark")!.textContent).toBe("hit");
    fireEvent.click(screen.getByText(/Crew/));
    expect(onOpen).toHaveBeenCalledWith(expect.objectContaining({ chatId: 7, messageId: 3 }));
  });
});

describe("jump to a month", () => {
  it("asks for the messages around the month that is clicked in the rail", async () => {
    const api = {
      messages: vi.fn().mockResolvedValue({ items: [], hasMoreBefore: false, hasMoreAfter: false }),
      media: vi.fn(),
      chatSearch: vi.fn().mockResolvedValue([]),
      timeline: vi.fn().mockResolvedValue([{ day: "2020-05-17", count: 3 }, { day: "2021-01-02", count: 1 }]),
      mediaList: vi.fn().mockResolvedValue({ items: [], total: 0 }),
    };
    render(<ChatView api={api as never} chat={chat} t={t} locale="en" onBack={vi.fn()} focus={null} />);
    await waitFor(() => expect(api.messages).toHaveBeenCalledTimes(1));

    fireEvent.click(await screen.findByRole("button", { name: /^May 2020/ }));

    await waitFor(() => expect(api.messages).toHaveBeenLastCalledWith(7, { aroundTs: new Date(2020, 4, 1).getTime() }));
    expect(screen.getByRole("button", { name: /^May 2020/ }).getAttribute("aria-current")).toBe("true");
  });

  it("offers the same months as a list for windows too narrow for the rail", async () => {
    const api = {
      messages: vi.fn().mockResolvedValue({ items: [], hasMoreBefore: false, hasMoreAfter: false }),
      media: vi.fn(), chatSearch: vi.fn().mockResolvedValue([]),
      timeline: vi.fn().mockResolvedValue([{ day: "2020-05-17", count: 3 }, { day: "2021-01-02", count: 1 }]),
      mediaList: vi.fn().mockResolvedValue({ items: [], total: 0 }),
    };
    render(<ChatView api={api as never} chat={chat} t={t} locale="en" onBack={vi.fn()} focus={null} />);
    const pick = (await screen.findByLabelText(t("jumpToMonth"))) as HTMLSelectElement;

    expect(Array.from(pick.options).map((o) => o.value)).toEqual(["", "2021-01", "2020-05"]);
    fireEvent.change(pick, { target: { value: "2020-05" } });

    await waitFor(() => expect(api.messages).toHaveBeenLastCalledWith(7, { aroundTs: new Date(2020, 4, 1).getTime() }));
  });

  it("does not keep a month marked when the jump failed", async () => {
    const api = {
      messages: vi.fn().mockResolvedValueOnce({ items: [], hasMoreBefore: false, hasMoreAfter: false }).mockRejectedValue(new Error("gone")),
      media: vi.fn(), chatSearch: vi.fn().mockResolvedValue([]),
      timeline: vi.fn().mockResolvedValue([{ day: "2020-05-17", count: 3 }]),
      mediaList: vi.fn().mockResolvedValue({ items: [], total: 0 }),
    };
    render(<ChatView api={api as never} chat={chat} t={t} locale="en" onBack={vi.fn()} focus={null} />);

    fireEvent.click(await screen.findByRole("button", { name: /^May 2020/ }));

    await screen.findByText("gone");
    expect(screen.getByRole("button", { name: /^May 2020/ }).getAttribute("aria-current")).toBeNull();
  });
});

describe("who am I", () => {
  it("saves the chosen name", async () => {
    const api = { people: vi.fn().mockResolvedValue(["Ann", "Bob"]), setMe: vi.fn().mockResolvedValue({}) };
    const onDone = vi.fn();
    render(<MePicker api={api as never} t={t} onDone={onDone} />);

    fireEvent.click(await screen.findByText("Bob"));

    await waitFor(() => expect(api.setMe).toHaveBeenCalledWith("Bob"));
    expect(onDone).toHaveBeenCalled();
  });
});

describe("media viewer", () => {
  const items = [
    { messageId: 1, ts: 1, kind: "photo", url: "/media/a.jpg", bytes: 1 },
    { messageId: 2, ts: 2, kind: "photo", url: "/media/b.jpg", bytes: 1 },
  ];

  it("closes on Escape and moves with the arrow keys", async () => {
    const onClose = vi.fn();
    const loadMedia = vi.fn().mockResolvedValue("blob:x");
    render(<MediaViewer t={t} items={items} index={0} loadMedia={loadMedia} onClose={onClose} />);

    fireEvent.keyDown(window, { key: "ArrowRight" });
    await waitFor(() => expect(loadMedia).toHaveBeenLastCalledWith("/media/b.jpg"));
    fireEvent.keyDown(window, { key: "Escape" });

    expect(onClose).toHaveBeenCalled();
  });
});
