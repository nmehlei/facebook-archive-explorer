import { describe, expect, it } from "vitest";
import { groupByYear } from "./years";
import type { ChatSummary } from "./types";

function chat(id: number, lastMs: number | null): ChatSummary {
  return { id, title: `Chat ${id}`, source: "regular", messageCount: 1, firstMs: lastMs, lastMs, lastPreview: null, lastNotice: null, isGroup: false, participantCount: 2, avatarSeed: `${id}` };
}
const at = (y: number, m = 6, d = 15, h = 12) => new Date(y, m - 1, d, h).getTime();

describe("groupByYear", () => {
  it("groups by year, newest year first, keeping the order inside a year", () => {
    const groups = groupByYear([chat(1, at(2018)), chat(2, at(2018, 1)), chat(3, at(2015))]);

    expect(groups.map((g) => [g.year, g.chats.map((c) => c.id)])).toEqual([[2018, [1, 2]], [2015, [3]]]);
  });

  it("puts an older year after a newer one even when the list is not sorted", () => {
    expect(groupByYear([chat(1, at(2015)), chat(2, at(2018))]).map((g) => g.year)).toEqual([2018, 2015]);
  });

  it("uses the local calendar year", () => {
    expect(groupByYear([chat(1, new Date(2016, 11, 31, 23, 30).getTime())])[0]!.year).toBe(2016);
  });

  it("lists chats without a date last, under no year", () => {
    const groups = groupByYear([chat(1, null), chat(2, at(2020))]);

    expect(groups.map((g) => g.year)).toEqual([2020, null]);
  });

  it("is empty for no chats, and quick for many", () => {
    expect(groupByYear([])).toEqual([]);
    const many = Array.from({ length: 400 }, (_, i) => chat(i, at(2010 + (i % 15), 1 + (i % 12))));
    const start = performance.now();

    expect(groupByYear(many).reduce((n, g) => n + g.chats.length, 0)).toBe(400);
    expect(performance.now() - start).toBeLessThan(1000);
  });
});
