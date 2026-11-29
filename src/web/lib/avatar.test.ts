import { describe, expect, it } from "vitest";
import { hueOf, ringsOf, tilesOf } from "./avatar";

const names = Array.from({ length: 60 }, (_, i) => `Person ${i}`);

describe("ring avatars (modern)", () => {
  it("are the same for the same seed", () => {
    expect(ringsOf("Ann")).toEqual(ringsOf("Ann"));
  });

  it("differ between people", () => {
    expect(new Set(names.map((n) => JSON.stringify(ringsOf(n)))).size).toBeGreaterThanOrEqual(58);
  });

  it("use every kind of ring and several colours", () => {
    const many = Array.from({ length: 300 }, (_, i) => ringsOf(`Name ${i}`));

    expect(new Set(many.map((d) => d.variant))).toEqual(new Set(["solid", "open", "split", "offset"]));
    expect(new Set(many.map((d) => d.hue)).size).toBeGreaterThanOrEqual(5);
  });

  it("keep to blues, slate, teal and violet", () => {
    for (let i = 0; i < 300; i++) {
      const { hue } = ringsOf(`Name ${i}`);
      expect(hue).toBeGreaterThanOrEqual(180);
      expect(hue).toBeLessThanOrEqual(265);
    }
  });
});

describe("tile avatars (retro)", () => {
  it("are the same for the same seed", () => {
    expect(tilesOf("Ann")).toEqual(tilesOf("Ann"));
  });

  it("differ between people", () => {
    expect(new Set(names.map((n) => JSON.stringify(tilesOf(n)))).size).toBeGreaterThanOrEqual(58);
  });

  it("are mirrored and never empty", () => {
    for (const name of names) {
      const { cells } = tilesOf(name);
      expect(cells.length).toBeGreaterThan(0);
      for (const [x, y] of cells) {
        expect(cells.some(([mx, my]) => mx === 3 - x && my === y)).toBe(true);
      }
    }
  });
});

describe("both styles", () => {
  it("cope with any seed", () => {
    for (const seed of ["", "👩‍👩‍👧", "r:some_thread_123", "x".repeat(5000)]) {
      expect(JSON.stringify(ringsOf(seed))).not.toContain("NaN");
      expect(JSON.stringify(tilesOf(seed))).not.toContain("NaN");
    }
    expect(hueOf("Ann")).toBeGreaterThanOrEqual(0);
    expect(hueOf("Ann")).toBeLessThan(360);
  });
});
