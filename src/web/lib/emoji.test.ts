import { describe, expect, it } from "vitest";
import { emojify, isEmojiOnly, legacyEmoji } from "./emoji";

const pua = (code: number) => String.fromCodePoint(code);

describe("old private-use emoji", () => {
  it("become the emoji they stood for", () => {
    expect(legacyEmoji(`a${pua(0xfe334)}b`)).not.toContain(pua(0xfe334));
    expect(legacyEmoji(pua(0xfe334))).toMatch(/\p{Extended_Pictographic}/u);
  });

  it("show a box when the code is unknown, never nothing", () => {
    expect(legacyEmoji(pua(0xfec15))).toBe("▯");
  });

  it("leave ordinary text and emoji alone", () => {
    expect(legacyEmoji("Grüße 👍 ok")).toBe("Grüße 👍 ok");
  });
});

describe("typed smileys", () => {
  it("become emoji when they stand alone, as on Facebook", () => {
    expect(emojify("hi :) ;) :D <3 (y)")).toBe("hi 🙂 😉 😀 ❤️ 👍");
    expect(emojify(":P\n:(")).toBe("😛\n🙁");
  });

  it("follow Facebook's own list for glasses, unsure and upset", () => {
    expect(emojify("B) B| 8| :\\ :-\\ >:-O")).toBe("🤓 😎 😎 😕 😕 😡");
  });

  it("stay as typed inside words and addresses, and when Facebook did not convert them", () => {
    const text = "http://example.invalid a:)b (8) xD ^^ -.-";
    expect(emojify(text)).toBe(text);
  });
});

describe("emoji-only messages", () => {
  it("are up to three emoji and nothing else", () => {
    expect(isEmojiOnly("👍")).toBe(true);
    expect(isEmojiOnly("❤️ 👨‍👩‍👧 🇩🇪")).toBe(true);
    expect(isEmojiOnly("😀😀😀😀")).toBe(false);
    expect(isEmojiOnly("ok 👍")).toBe(false);
    expect(isEmojiOnly("123")).toBe(false);
    expect(isEmojiOnly("  ")).toBe(false);
  });
});
