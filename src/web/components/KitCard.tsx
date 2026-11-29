import type { Translate } from "@/lib/i18n";

const RELEASES = "https://github.com/nmehlei/facebook-archive-explorer/releases";

/** Whether the capsule carries the program itself, and the way to add it. */
export function KitCard({ t, kits, busy, onAdd }: { t: Translate; kits: string[]; busy: boolean; onAdd: () => void }) {
  return (
    <section className="card kit">
      <h2>{t("kitTitle")}</h2>
      <p>{t("kitWhy")}</p>
      {kits.length === 0 ? (
        <p className="muted">{t("kitNone")}</p>
      ) : (
        <ul className="downloads">
          {kits.map((kit) => <li key={kit} className="path">{kit}</li>)}
        </ul>
      )}
      <p className="muted">
        {t("kitHow")} <a href={RELEASES} target="_blank" rel="noreferrer noopener">{t("kitReleases")}</a>
      </p>
      <button className="button secondary" disabled={busy} onClick={onAdd}>{t("kitAdd")}</button>
    </section>
  );
}
