import { GOOGLE_EMOJI } from "./emoji-table";

// Display only: the capsule keeps exactly what was written. The pictures come from the computer's emoji font.

/** Older messages hold Google's private-use code points, which no current font draws. */
export function legacyEmoji(text: string): string {
  return text.replace(/[\u{FE000}-\u{FEFFF}]/gu, (ch) => {
    const codes = GOOGLE_EMOJI[ch.codePointAt(0)!.toString(16)];
    return codes ? String.fromCodePoint(...codes.split(" ").map((c) => parseInt(c, 16))) : "▯";
  });
}

/**
 * The typed smileys Facebook turned into pictures, after a 2009 list of its chat codes
 * (dotcomunderground.com, "facebook-chat-emoticons-smiles-emotions-emotes"); "(y)" and "(n)" are not on it.
 * "xD", "^^" and "-.-" are not on it either and stay text.
 */
const SMILEYS = new Map<string, string>(
  (
    [
      [":) :-) :] =)", "🙂"],
      [":( :-( :[ =(", "🙁"],
      [":P :-P :p :-p =P", "😛"],
      [":D :-D =D", "😀"],
      [":O :-O :o :-o", "😮"],
      [";) ;-)", "😉"],
      ["B) B-) 8-)", "🤓"], // not "8)": that is also how people number a list
      ["B| B-| 8| 8-|", "😎"],
      [">:( >:-(", "😠"],
      [":/ :-/ :\\ :-\\", "😕"],
      [":'(", "😢"],
      ["3:) 3:-)", "😈"],
      ["O:) O:-)", "😇"],
      [":* :-*", "😘"],
      ["<3", "❤️"],
      ["^_^", "😊"],
      ["-_-", "😑"],
      ["o.O O.o", "😳"],
      [">:O >:o >:-O >:-o", "😡"],
      [":3", "😺"],
      ["(y) (Y)", "👍"],
      ["(n) (N)", "👎"],
    ] as const
  ).flatMap(([typed, emoji]) => typed.split(" ").map((t) => [t, emoji] as [string, string])),
);

/** Message text as shown: old codes repaired, and smileys that stand alone replaced. */
export function emojify(text: string): string {
  return legacyEmoji(text)
    .split(/(\s+)/)
    .map((word) => SMILEYS.get(word) ?? word)
    .join("");
}

const EMOJI = /^(\p{Extended_Pictographic}|\p{Regional_Indicator}{2})/u;

/** One to three emoji and nothing else: Messenger shows those large. */
export function isEmojiOnly(text: string): boolean {
  const compact = text.replace(/\s+/g, "");
  if (!compact) {
    return false;
  }
  const graphemes = Array.from(new Intl.Segmenter().segment(compact), (s) => s.segment);
  return graphemes.length <= 3 && graphemes.every((g) => EMOJI.test(g));
}
