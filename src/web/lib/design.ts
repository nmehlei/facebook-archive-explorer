import { createContext, useContext } from "react";

/** Two looks of one layout. The colours and sizes of each are CSS variables under [data-design]. */
export type Design = "modern" | "retro";

export function isDesign(value: unknown): value is Design {
  return value === "modern" || value === "retro";
}

export const DesignContext = createContext<Design>("modern");

export function useDesign(): Design {
  return useContext(DesignContext);
}
