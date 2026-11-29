"use client";

import { useEffect, useState } from "react";
import { designOf, type Shape } from "@/lib/avatar";

function Drawn({ shape: { kind, x, y, size, turn, colour } }: { shape: Shape }) {
  const r = size / 2;
  const at = `rotate(${turn} ${x} ${y})`;
  switch (kind) {
    case "circle":
      return <circle cx={x} cy={y} r={r} fill={colour} />;
    case "ring":
      return <circle cx={x} cy={y} r={r} fill="none" stroke={colour} strokeWidth={size / 4} />;
    case "triangle":
      return <path d={`M${x} ${y - r}L${x + r} ${y + r}H${x - r}Z`} fill={colour} transform={at} />;
    case "bar":
      return <rect x={x - 40} y={y - size / 6} width="80" height={size / 3} fill={colour} transform={at} />;
    case "half":
      return <path d={`M${x - r} ${y}a${r} ${r} 0 0 0 ${size} 0Z`} fill={colour} transform={at} />;
  }
}

function Art({ seed }: { seed: string }) {
  const design = designOf(seed);
  return (
    <svg className="art" viewBox="0 0 64 64">
      <rect width="64" height="64" fill={design.background} />
      {design.shapes.map((shape, i) => <Drawn key={i} shape={shape} />)}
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

/** A picture: round for a person, two overlapping ones for a group. */
export function Avatar({ seed, group = false, size = 48, src, load }: Props) {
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
