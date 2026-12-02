import { describe, expect, it } from "vitest";
import { dateHint, dateLocale, parseDate, writeDate } from "./dates";
import { formatDate, formatMonth } from "./format";

describe("date layout", () => {
  it("follows the browser unless a layout is chosen", () => {
    expect(dateLocale("auto", "de-AT")).toBe("de-AT");
    expect(dateLocale("de-DE", "en-US")).toBe("de-DE");
    expect(dateLocale("auto", undefined)).toBe("en-GB");
  });

  it("shows dates and months in that layout", () => {
    const day = new Date(2024, 6, 3).getTime();
    expect(formatDate(day, "de-DE")).toBe("03.07.2024");
    expect(formatMonth(day, "de-DE")).toBe("Juli 2024");
  });

  it("reads typed dates in the order of the layout", () => {
    expect(parseDate("3.7.2024", "de-DE")).toBe("2024-07-03");
    expect(parseDate("03/07/2024", "en-GB")).toBe("2024-07-03");
    expect(parseDate("7/3/2024", "en-US")).toBe("2024-07-03");
    expect(parseDate("2024-07-03", "de-DE")).toBe("2024-07-03"); // ISO is never ambiguous
  });

  it("refuses unfinished and impossible dates", () => {
    for (const text of ["", "3.7.", "3.7.24", "31.02.2024", "1.13.2024", "abc"]) {
      expect(parseDate(text, "de-DE")).toBeNull();
    }
  });

  it("tells which layout it expects, and writes dates in it", () => {
    expect(dateHint("de-DE", "de")).toBe("TT.MM.JJJJ");
    expect(dateHint("en-US", "en")).toBe("MM/DD/YYYY");
    expect(dateHint("fr-FR", "fr")).toBe("JJ/MM/AAAA");
    expect(dateHint("es-ES", "es")).toBe("DD/MM/AAAA");
    expect(dateHint("it-IT", "it")).toBe("GG/MM/AAAA");
    expect(dateHint("nl-NL", "nl")).toBe("DD-MM-JJJJ");
    expect(writeDate("2024-07-03", "de-DE")).toBe("03.07.2024");
  });
});
