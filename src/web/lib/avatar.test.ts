import { describe, expect, it } from "vitest";
import { designOf, hueOf } from "./avatar";

describe("generated avatars", () => {
  it("are the same for the same seed", () => {
    expect(designOf("Ann")).toEqual(designOf("Ann"));
  });

  it("differ between people", () => {
    const names = Array.from({ length: 500 }, (_, i) => `Person ${i}`);
    expect(new Set(names.map((n) => JSON.stringify(designOf(n)))).size).toBe(500);
  });

  it("cope with any seed", () => {
    for (const seed of ["", "👩‍👩‍👧", "r:some_thread_123", "x".repeat(5000)]) {
      const design = designOf(seed);
      expect(design.shapes.length).toBeGreaterThanOrEqual(3);
      expect(JSON.stringify(design)).not.toContain("NaN");
    }
    expect(hueOf("Ann")).toBeGreaterThanOrEqual(0);
    expect(hueOf("Ann")).toBeLessThan(360);
  });
});
