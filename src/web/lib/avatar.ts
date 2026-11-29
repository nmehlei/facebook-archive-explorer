// Abstract pictures generated from a seed. The same seed gives the same picture, in every version: changing
// anything here changes everybody's picture.

export interface Shape {
  kind: "circle" | "ring" | "triangle" | "bar" | "half";
  x: number;
  y: number;
  size: number;
  turn: number;
  colour: string;
}

export interface Design {
  background: string;
  shapes: Shape[];
}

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

const KINDS: Shape["kind"][] = ["circle", "ring", "triangle", "bar", "half"];

export function designOf(seed: string): Design {
  const next = sequence(hash(seed));
  const between = (low: number, high: number) => Math.round(low + next() * (high - low));
  const hue = between(0, 359);
  const hsl = (turn: number, lightness: number) => `hsl(${(hue + turn) % 360} 70% ${lightness}%)`;
  const colours = [hsl(between(25, 70), between(60, 78)), hsl(between(150, 210), between(55, 72)), hsl(between(280, 330), between(78, 90))];
  return {
    background: hsl(0, between(36, 52)),
    shapes: colours.map((colour) => ({
      kind: KINDS[between(0, KINDS.length - 1)]!,
      x: between(14, 50),
      y: between(14, 50),
      size: between(20, 38),
      turn: between(0, 359),
      colour,
    })),
  };
}
