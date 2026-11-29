// Abstract pictures generated from a seed. The same seed gives the same picture, in every version: changing
// anything here changes everybody's picture.

/** FNV-1a over the UTF-16 units. */
function hash(seed: string): number {
  let h = 0x811c9dc5;
  for (let i = 0; i < seed.length; i++) {
    h = Math.imul(h ^ seed.charCodeAt(i), 0x01000193);
  }
  return h >>> 0;
}

/** mulberry32: a tiny repeatable sequence of numbers in [0, 1). */
function sequence(start: number): () => number {
  let a = start;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export function hueOf(seed: string): number {
  return hash(seed) % 360;
}

export type RingVariant = "solid" | "open" | "split" | "offset";

export interface RingDesign {
  /** 180 to 265: teal, slate and blue to violet, the family of the two designs' blues. */
  hue: number;
  saturation: number;
  /** A dark ground with light rings, or the other way round. */
  dark: boolean;
  variant: RingVariant;
  /** Only the offset variant moves its rings off the centre. */
  dx: number;
  dy: number;
}

const VARIANTS: RingVariant[] = ["solid", "open", "split", "offset"];

/** The modern design's picture: three rings in one blue-ish colour. */
export function ringsOf(seed: string): RingDesign {
  const next = sequence(hash(seed));
  const between = (low: number, high: number) => Math.round(low + next() * (high - low));
  const variant = VARIANTS[between(0, VARIANTS.length - 1)]!;
  const hue = between(180, 265);
  const saturation = [22, 45, 70][between(0, 2)]!;
  const dark = next() > 0.5;
  const dx = between(-4, 4);
  const dy = between(-4, 4);
  return { hue, saturation, dark, variant, dx: variant === "offset" ? dx : 0, dy: variant === "offset" ? dy : 0 };
}

export interface TileDesign {
  ground: string;
  ink: string;
  /** Filled cells [x, y] of a 4 by 4 grid, mirrored left to right. */
  cells: [number, number][];
}

const GROUNDS = ["#dfe3ee", "#e6e2dc", "#dde8e6", "#e8e0ea"];
const INKS = ["#6d84b4", "#8b9dc3", "#5b7a8c", "#8a7a9e", "#9a8a72"];

/** The retro design's picture: a small mirrored pattern of tiles in the muted colours of old Facebook. */
export function tilesOf(seed: string): TileDesign {
  const next = sequence(hash(seed));
  const ground = GROUNDS[Math.floor(next() * GROUNDS.length)]!;
  const ink = INKS[Math.floor(next() * INKS.length)]!;
  const cells: [number, number][] = [];
  for (let y = 0; y < 4; y++) {
    for (let x = 0; x < 2; x++) {
      if (next() > 0.5) {
        cells.push([x, y], [3 - x, y]);
      }
    }
  }
  return { ground, ink, cells: cells.length > 0 ? cells : [[1, 1], [2, 1]] };
}
