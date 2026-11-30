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

/** Picture width in a transcript, in px. The stylesheet's --avatar is the same number: the column is as wide as the picture. */
export const AVATAR_SIZE: Record<Design, number> = { modern: 40, retro: 32 };
