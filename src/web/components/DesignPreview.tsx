import type { Design } from "@/lib/design";

const ROWS = [14, 26, 38, 50];

/**
 * A miniature of the layout in one design: sidebar with rows, a transcript, the month rail. It carries its own
 * data-design, so it is drawn in that design's colours (and in light or dark like the page).
 */
export function DesignPreview({ design }: { design: Design }) {
  const retro = design === "retro";
  const fill = (name: string, opacity?: number) => ({ fill: `var(--${name})`, opacity });
  return (
    <span data-design={design} data-preview={design} className="preview">
      <svg viewBox="0 0 120 72" width="120" height="72" aria-hidden="true">
        <rect width="120" height="72" style={fill("panel")} />
        <rect width="40" height="72" style={fill("side")} />
        {retro && <rect width="40" height="10" style={fill("brand-bg")} />}
        {ROWS.map((y, i) => (
          <g key={y}>
            <rect x="5" y={y} width="8" height="8" rx={retro ? 0 : 2.5} style={fill(i === 1 ? "side-select" : "side-muted", i === 1 ? undefined : 0.55)} />
            <rect x="17" y={y + 1} width={i === 1 ? 18 : 14} height="2.5" rx="1" style={fill(i === 1 ? "side-select" : "side-ink", i === 1 ? undefined : 0.8)} />
            <rect x="17" y={y + 5} width="12" height="2" rx="1" style={fill("side-muted", 0.7)} />
          </g>
        ))}
        <rect x="48" y="8" width="26" height="3" rx="1" style={fill("name")} />
        <rect x="48" y="14" width="52" height="3" rx="1" style={fill("text", 0.7)} />
        {!retro && <rect x="46" y="26" width="58" height="14" rx="3" style={fill("mine")} />}
        <rect x="48" y="28" width="22" height="3" rx="1" style={fill("name")} />
        <rect x="48" y="34" width="44" height="3" rx="1" style={fill("text", 0.7)} />
        <rect x="48" y="48" width="24" height="3" rx="1" style={fill("name")} />
        <rect x="48" y="54" width="36" height="3" rx="1" style={fill("text", 0.7)} />
        {[10, 20, 14, 26].map((w, i) => <rect key={i} x="108" y={10 + i * 6} width={w * 0.45} height="3" rx="1" style={fill("bar")} />)}
      </svg>
    </span>
  );
}
