"use client";

import { useEffect, useState } from "react";
import type { Client } from "@/lib/api";
import type { Translate } from "@/lib/i18n";

export function MePicker({ api, t, onDone }: { api: Pick<Client, "people" | "setMe">; t: Translate; onDone: () => void }) {
  const [people, setPeople] = useState<string[]>([]);
  useEffect(() => {
    let live = true;
    api.people().then((list) => live && setPeople(list), () => undefined);
    return () => {
      live = false;
    };
  }, [api]);
  if (people.length === 0) {
    return null;
  }
  return (
    <div className="card mepicker">
      <h2>{t("whoAmI")}</h2>
      <p className="muted">{t("whoAmIText")}</p>
      <div className="row">
        {people.slice(0, 12).map((name) => (
          <button key={name} className="button secondary" onClick={() => void api.setMe(name).then(onDone)}>{name}</button>
        ))}
      </div>
    </div>
  );
}
