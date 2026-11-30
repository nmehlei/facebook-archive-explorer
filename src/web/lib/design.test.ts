import { renderHook } from "@testing-library/react";
import { createElement } from "react";
import { describe, expect, it } from "vitest";
import { DesignContext, isDesign, useDesign } from "./design";

describe("design", () => {
  it("is what the provider says", () => {
    const { result } = renderHook(() => useDesign(), {
      wrapper: ({ children }) => createElement(DesignContext.Provider, { value: "retro" }, children),
    });

    expect(result.current).toBe("retro");
  });

  it("is modern without a provider", () => {
    expect(renderHook(() => useDesign()).result.current).toBe("modern");
  });

  it("knows only the two designs", () => {
    expect(["modern", "retro", "neon", "", null].map(isDesign)).toEqual([true, true, false, false, false]);
  });
});
