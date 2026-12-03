import { describe, expect, it } from "vitest";
import { LOCALES, localeOf, messages, translator } from "./i18n";

const placeholders = (text: string) => [...text.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort();

describe("languages", () => {
  it("lists English first, then the others by their own name", () => {
    expect(LOCALES.map(([code]) => code)).toEqual(["en", "de", "es", "fr", "it", "nl"]);
    expect(LOCALES.map(([, name]) => name)).toEqual(["English", "Deutsch", "Español", "Français", "Italiano", "Nederlands"]);
  });

  it("has every text in every language, with the same placeholders and none left empty", () => {
    for (const [code] of LOCALES) {
      for (const [key, english] of Object.entries(messages.en)) {
        const text = (messages[code] as Record<string, string | undefined>)[key];
        expect(text, `${code}.${key}`).toBeTruthy();
        expect(placeholders(text!), `${code}.${key}`).toEqual(placeholders(english));
      }
    }
  });

  it("follows the browser's language for the ones it knows, English otherwise", () => {
    expect([undefined, "", "en-US", "pt-BR", "ja"].map((l) => localeOf(l))).toEqual(["en", "en", "en", "en", "en"]);
    expect(["de-AT", "DE", "es-MX", "fr-CH", "it", "nl-BE"].map((l) => localeOf(l))).toEqual(["de", "de", "es", "fr", "it", "nl"]);
  });

  it("fills in values", () => {
    expect(translator("fr")("selected", { count: 3 })).toContain("3");
  });
});
