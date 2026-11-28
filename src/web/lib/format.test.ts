import { describe, expect, it } from "vitest";
import { dayKey, formatDate, formatDay, formatTime, localDate } from "./format";

describe("dates", () => {
  it("never throw for a timestamp outside the range of a date", () => {
    for (const ts of [9e15, -9e15, Number.NaN, Number.MAX_SAFE_INTEGER]) {
      expect(formatDay(ts, "en")).toBe("—");
      expect(formatTime(ts, "en")).toBe("—");
      expect(formatDate(ts, "en")).toBe("—");
      expect(typeof dayKey(ts)).toBe("string");
    }
  });

  it("builds a local date, with years below 100 as written", () => {
    expect(new Date(localDate(50, 1, 2)).getFullYear()).toBe(50);
    expect(localDate(2020, 5, 17)).toBe(new Date(2020, 4, 17).getTime());
    expect(localDate(2020, 5, 17)).not.toBeNull();
  });
});
