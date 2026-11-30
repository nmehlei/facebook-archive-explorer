"use client";

import { useEffect, useState } from "react";
import { ringsOf, tilesOf } from "@/lib/avatar";
import { useDesign } from "@/lib/design";

const RING_RADII = [17, 11, 5.5];

function Rings({ seed }: { seed: string }) {
  const { hue, saturation, dark, variant, dx, dy } = ringsOf(seed);
  const colour = (i: number) => `hsl(${hue} ${saturation}% ${(dark ? [62, 78, 90] : [58, 42, 28])[i]}%)`;
  return (
    <svg className="art" data-style="rings" viewBox="0 0 40 40">
      <rect width="40" height="40" fill={`hsl(${hue} ${saturation}% ${dark ? 26 : 86}%)`} />
      {RING_RADII.map((r, i) => {
        const cx = 20 + (dx * i) / 2;
        const cy = 20 + (dy * i) / 2;
        if (variant === "open" && i === 0) {
          return <circle key={i} cx={cx} cy={cy} r={r - 1.5} fill="none" stroke={colour(i)} strokeWidth="3" />;
        }
        if (variant === "split" && i === 1) {
          return <path key={i} d={`M${cx} ${cy - r}A${r} ${r} 0 0 0 ${cx} ${cy + r}Z`} fill={colour(i)} />;
        }
        return <circle key={i} cx={cx} cy={cy} r={r} fill={colour(i)} />;
      })}
    </svg>
  );
}

function Tiles({ seed }: { seed: string }) {
  const { ground, ink, cells } = tilesOf(seed);
  return (
    <svg className="art" data-style="tiles" viewBox="0 0 4 4" shapeRendering="crispEdges">
      <rect width="4" height="4" fill={ground} />
      {cells.map(([x, y]) => <rect key={`${x}-${y}`} x={x} y={y} width="1.02" height="1.02" fill={ink} />)}
    </svg>
  );
}

interface Props {
  /** The same seed always gives the same picture. */
  seed: string;
  group?: boolean;
  size?: number;
  /** A picture in the capsule. A download holds only the owner's own. */
  src?: string | null;
  load?: (url: string) => Promise<string>;
}

/** A picture: rings (modern) or tiles (retro) for a person; for a group two overlapping ones, or a mosaic of four. */
export function Avatar({ seed, group = false, size = 48, src, load }: Props) {
  const retro = useDesign() === "retro";
  const Art = retro ? Tiles : Rings;
  const [picture, setPicture] = useState<{ src: string; blob: string } | null>(null);
  useEffect(() => {
    if (!src || !load) {
      return;
    }
    let live = true;
    load(src).then((blob) => live && setPicture({ src, blob }), () => undefined);
    return () => {
      live = false;
    };
  }, [src, load]);
  if (group && retro) {
    return (
      <span className="avatar-mosaic" style={{ width: size, height: size }} aria-hidden="true">
        {[1, 2, 3, 4].map((i) => <Tiles key={i} seed={`${seed}/${i}`} />)}
      </span>
    );
  }
  if (group) {
    return (
      <span className="avatar-pair" style={{ width: size, height: size }} aria-hidden="true">
        <span className="avatar"><Art seed={`${seed}/1`} /></span>
        <span className="avatar"><Art seed={`${seed}/2`} /></span>
      </span>
    );
  }
  return (
    <span className="avatar" style={{ width: size, height: size }} aria-hidden="true">
      {src && picture?.src === src ? <img src={picture.blob} alt="" /> : <Art seed={seed} />}
    </span>
  );
}
