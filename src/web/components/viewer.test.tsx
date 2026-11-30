import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { Avatar } from "./Avatar";
import { ChatList } from "./ChatList";
import { ChatView } from "./ChatView";
import { MessageList } from "./MessageList";
import { DesignContext } from "@/lib/design";
import { messages as texts, translator } from "@/lib/i18n";
import type { Attachment, ChatSummary, Message } from "@/lib/types";

afterEach(cleanup);

const t = translator("en");
const day = (d: number, h = 12) => new Date(2024, 0, d, h, 0, 0).getTime();

function msg(id: number, ts: number, sender: string, patch: Partial<Message> = {}): Message {
  return { id, ts, sender, mine: sender === "Me", text: `text ${id}`, type: null, unsent: false, callSeconds: null, share: null, reactions: [], attachments: [], notice: null, ...patch };
}

function list(items: Message[], loadMedia = vi.fn(() => Promise.resolve("blob:x"))) {
  return { loadMedia, ...render(<MessageList t={t} locale="en" messages={items} loadMedia={loadMedia} />) };
}

const photo = (url: string | null, patch: Partial<Attachment> = {}): Attachment => ({ kind: "photo", ref: "a.jpg", url, bytes: 1, remote: false, ...patch });

describe("message list", () => {
  it("renders day dividers and names each speaker once per turn, yourself included", () => {
    const { container } = list([
      msg(1, day(1), "Ann"), msg(2, day(1) + 60_000, "Ann"), msg(3, day(1, 14), "Bob"), msg(4, day(2), "Me"),
    ]);

    expect(container.querySelectorAll(".day")).toHaveLength(2);
    expect(Array.from(container.querySelectorAll(".sender")).map((e) => e.textContent)).toEqual(["Ann", "Bob", t("me")]);
    expect(container.querySelectorAll(".turn")).toHaveLength(3);
    expect(container.querySelectorAll(".turn .msg")).toHaveLength(4);
  });

  it("starts a new turn after a long pause, so each time stays visible", () => {
    const { container } = list([msg(1, day(1, 9), "Ann"), msg(2, day(1, 9) + 5 * 60_000, "Ann"), msg(3, day(1, 22), "Ann")]);

    expect(container.querySelectorAll(".turn")).toHaveLength(2);
    expect(Array.from(container.querySelectorAll(".head .time")).map((e) => e.textContent)).toHaveLength(2);
  });

  it("puts everybody's text in the same place: one picture column, one body, in every turn", () => {
    const { container } = list([msg(1, day(1), "Ann"), msg(2, day(1, 13), "Me")]);

    expect(container.querySelectorAll(".turn")).toHaveLength(2);
    for (const turn of Array.from(container.querySelectorAll(".turn"))) {
      expect(Array.from(turn.children).map((c) => c.className.split(" ")[0])).toEqual(["avatar", "body"]);
    }
  });

  it("shows the time in the head of a turn and on each later message of it", () => {
    const { container } = list([msg(1, day(1), "Ann"), msg(2, day(1) + 60_000, "Ann")]);

    expect(container.querySelectorAll(".head .time")).toHaveLength(1);
    expect(container.querySelectorAll(".msg .time")).toHaveLength(1); // the second message
  });

  it("gives unsent, call and missing-file messages their own text", () => {
    list([
      msg(1, day(1), "Ann", { text: null, unsent: true }),
      msg(2, day(1, 13), "Ann", { text: null, type: "Call", callSeconds: 245 }),
      msg(3, day(1, 14), "Ann", { text: null, attachments: [photo(null)] }),
    ]);

    expect(screen.getByText(t("unsent"))).toBeTruthy();
    expect(screen.getByText(t("call", { duration: "4 min 5 s" }))).toBeTruthy();
    expect(screen.getByText(t("fileMissing"))).toBeTruthy();
  });

  it("shows a shared link as text, never as an anchor", () => {
    const { container } = list([msg(1, day(1), "Ann", { share: { link: "https://example.invalid/page", text: "a title" } })]);

    expect(screen.getByText("https://example.invalid/page")).toBeTruthy();
    expect(container.querySelector("a")).toBeNull();
  });

  it("loads only files that are in the capsule, never a remote reference", async () => {
    const loadMedia = vi.fn(() => Promise.resolve("blob:x"));
    const { container } = list([
      msg(1, day(1), "Ann", { text: null, attachments: [photo("/media/ab/x.jpg"), photo(null, { ref: "https://example.invalid/r.jpg", remote: true })] }),
    ], loadMedia);

    await waitFor(() => expect(container.querySelector("img")).not.toBeNull());
    expect(loadMedia).toHaveBeenCalledTimes(1);
    expect(loadMedia).toHaveBeenCalledWith("/media/ab/x.jpg");
    expect(screen.getByText(t("remoteSaved"))).toBeTruthy();
  });

  it("shows reactions", () => {
    list([msg(1, day(1), "Ann", { reactions: [{ actor: "Bob", emoji: "👍" }] })]);

    expect(screen.getByTitle("Bob").textContent).toContain("👍");
  });
});

const chat = (id: number, title: string): ChatSummary => ({
  id, title, source: "regular", messageCount: 3, firstMs: day(1), lastMs: day(2), lastPreview: "hello", isGroup: false, participantCount: 2, avatarSeed: title, lastNotice: null,
});

describe("chat list", () => {
  it("lists chats, filters through the callback and selects", () => {
    const onSelect = vi.fn();
    const onFilter = vi.fn();
    render(<ChatList t={t} locale="en" chats={[chat(1, "Crew"), chat(2, "Family")]} selected={null} filter="" onFilter={onFilter} onSelect={onSelect} />);

    fireEvent.change(screen.getByRole("searchbox"), { target: { value: "fam" } });
    fireEvent.click(screen.getByText("Family"));

    expect(onFilter).toHaveBeenCalledWith("fam");
    expect(onSelect).toHaveBeenCalledWith(expect.objectContaining({ id: 2 }));
  });
});

describe("chat list by year", () => {
  const dated = (id: number, title: string, year: number): ChatSummary => ({ ...chat(id, title), lastMs: new Date(year, 5, 1).getTime() });
  const show = (chats = [dated(1, "Old", 2015), dated(2, "New", 2018), dated(3, "Newer", 2018)]) =>
    render(<ChatList t={t} locale="en" chats={chats} selected={null} filter="" onFilter={vi.fn()} onSelect={vi.fn()} />);

  it("puts chats under their year, newest year first, with nothing but the year", () => {
    show();

    expect(screen.getAllByRole("heading", { level: 3 }).map((h) => h.textContent)).toEqual(["2018", "2015"]);
    expect(screen.queryByText(/last active/i)).toBeNull();
  });

  it("lists a chat without any date under a heading of its own, last", () => {
    show([dated(1, "Dated", 2016), { ...chat(2, "Undated"), lastMs: null }]);

    expect(screen.getAllByRole("heading", { level: 3 }).map((h) => h.textContent)).toEqual(["2016", t("noDate")]);
  });
});

describe("avatars in the two designs", () => {
  const inDesign = (design: "modern" | "retro", group: boolean) =>
    render(<DesignContext.Provider value={design}><Avatar seed="Crew" group={group} /></DesignContext.Provider>).container;

  it("draw rings for a person in the modern design and tiles in the retro one", () => {
    expect(inDesign("modern", false).querySelector("svg.art[data-style='rings']")).not.toBeNull();
    cleanup();
    expect(inDesign("retro", false).querySelector("svg.art[data-style='tiles']")).not.toBeNull();
  });

  it("draw two overlapping pictures for a group in the modern design and a mosaic of four in the retro one", () => {
    expect(inDesign("modern", true).querySelectorAll(".avatar-pair svg.art")).toHaveLength(2);
    cleanup();
    expect(inDesign("retro", true).querySelectorAll(".avatar-mosaic svg.art")).toHaveLength(4);
  });
});

describe("own picture", () => {
  it("shows a picture from the capsule in place of the initials", async () => {
    const load = vi.fn(() => Promise.resolve("blob:me"));
    const { container } = render(<Avatar seed="Mara Muster" src="/media/ab/me.jpg" load={load} />);

    expect(container.querySelector(".avatar svg.art")).not.toBeNull(); // generated until it has arrived
    await waitFor(() => expect(container.querySelector(".avatar img")?.getAttribute("src")).toBe("blob:me"));
    expect(load).toHaveBeenCalledWith("/media/ab/me.jpg");
  });
});

describe("emoji", () => {
  it("shows typed smileys as emoji", () => {
    list([msg(1, day(1), "Ann", { text: "bis gleich :)" })]);

    expect(screen.getByText("bis gleich 🙂")).toBeTruthy();
  });

  it("shows a message of only emoji large", () => {
    const { container } = list([msg(1, day(1), "Ann", { text: "<3" }), msg(2, day(1, 13), "Ann", { text: "ok <3" })]);

    expect(container.querySelectorAll(".msg.jumbo")).toHaveLength(1);
  });
});

describe("notices", () => {
  it("shows a file that Facebook did not keep as a card, not as ordinary text", () => {
    const { container } = list([msg(1, day(1), "Ann", { text: null, notice: "attachment" })]);

    const card = container.querySelector(".notice");
    expect(card?.textContent).toContain(t("noticeAttachment"));
    expect(card?.textContent).toContain(t("noticeGone"));
  });

  it("shows no card when the attachment itself is there", () => {
    const { container } = list([msg(1, day(1), "Ann", { text: null, notice: "attachment", attachments: [photo("/media/ab/x.jpg")] })]);

    expect(container.querySelector(".notice")).toBeNull();
    expect(container.querySelector(".att")).not.toBeNull();
  });

  it("shows no card when the shared link is there", () => {
    const { container } = list([msg(1, day(1), "Ann", { text: null, notice: "link", share: { link: "https://example.invalid/p", text: null } })]);

    expect(container.querySelector(".notice")).toBeNull();
    expect(screen.getByText("https://example.invalid/p")).toBeTruthy();
  });
});

describe("chat kinds", () => {
  const chats = [
    { ...chat(1, "Ann"), isGroup: false },
    { ...chat(2, "Crew"), isGroup: true, participantCount: 5 },
  ];
  const show = () => render(<ChatList t={t} locale="en" chats={chats} selected={null} filter="" onFilter={vi.fn()} onSelect={vi.fn()} />);

  it("marks groups and tells how many people are in them", () => {
    show();

    expect(screen.getByText(t("people", { count: 5 }))).toBeTruthy();
    expect(screen.queryByText(t("groupChat"))).toBeNull(); // the paired picture says "group"; the list needs no label
  });

  it("filters by private chats and groups", () => {
    show();

    fireEvent.click(screen.getByRole("tab", { name: t("filterGroups") }));
    expect(screen.queryByText("Ann")).toBeNull();
    expect(screen.getByText("Crew")).toBeTruthy();

    fireEvent.click(screen.getByRole("tab", { name: t("filterPrivate") }));
    expect(screen.getByText("Ann")).toBeTruthy();
    expect(screen.queryByText("Crew")).toBeNull();
  });

  it("styles private chats and groups differently", () => {
    const { container } = show();
    const [ann, crew] = Array.from(container.querySelectorAll("button.chat"));

    expect(ann!.classList.contains("group")).toBe(false);
    expect(crew!.classList.contains("group")).toBe(true);
    expect(ann!.querySelectorAll(".avatar svg.art")).toHaveLength(1); // one round picture
    expect(crew!.querySelectorAll(".avatar-pair svg.art")).toHaveLength(2); // two, overlapping
    expect(crew!.querySelector(".chat-people")?.textContent).toBe(t("people", { count: 5 }));
    expect(ann!.querySelector(".chat-people")).toBeNull();
  });

  it("previews a notice in the app's own words", () => {
    render(<ChatList t={t} locale="en" chats={[{ ...chat(1, "Ann"), lastPreview: null, lastNotice: "attachment" }]} selected={null} filter="" onFilter={vi.fn()} onSelect={vi.fn()} />);

    expect(screen.getByText(`📎 ${t("noticeAttachment")}`)).toBeTruthy();
  });

  it("names senders in a group even when only two of them are on screen", () => {
    const { container } = render(<MessageList t={t} locale="en" group messages={[msg(1, day(1), "Ann"), msg(2, day(1, 13), "Me")]} loadMedia={vi.fn()} />);

    expect(container.querySelector(".sender")?.textContent).toBe("Ann");
  });
});

describe("chat view", () => {
  it("shows the newest page and loads earlier messages before the first one", async () => {
    const api = {
      messages: vi.fn()
        .mockResolvedValueOnce({ items: [msg(11, day(2), "Ann"), msg(12, day(2, 13), "Me")], hasMoreBefore: true, hasMoreAfter: false })
        .mockResolvedValueOnce({ items: [msg(10, day(1), "Ann")], hasMoreBefore: false, hasMoreAfter: true }),
      media: vi.fn(),
      chatSearch: vi.fn(),
      timeline: vi.fn().mockResolvedValue([]),
      mediaList: vi.fn(),
    };
    render(<ChatView api={api as never} chat={chat(1, "Crew")} t={t} locale="en" onBack={vi.fn()} focus={null} />);

    await screen.findByText("text 12");
    fireEvent.click(screen.getByText(t("loadEarlier")));

    await screen.findByText("text 10");
    expect(api.messages).toHaveBeenLastCalledWith(1, { before: 11 });
    expect(screen.queryByText(t("loadEarlier"))).toBeNull();
  });
});

describe("texts", () => {
  it("has German for every key", () => {
    expect(Object.keys(texts.de).sort()).toEqual(Object.keys(texts.en).sort());
    expect(Object.values(texts.de).every((v) => v.length > 0)).toBe(true);
  });
});
