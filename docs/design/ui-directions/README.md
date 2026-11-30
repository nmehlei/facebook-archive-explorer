# UI directions

Three directions for the redesign, compared on 2026-11-29, kept so that the choice can be made again later. The
interface before them was judged plainly ugly: a large header, stacked toolbars, clashing avatar colours, a timeline
that looked broken for short chats and messages pushed to opposite edges.

[directions.html](directions.html) holds all three; open it in a browser. All people and messages are invented. The
mockups are sketches: they show one open group chat in light mode at 1280 × 760, not search, setup, dark mode, private
chats or narrow windows.

All three drop the large header, use calmer avatars and mark groups without accent stripes.

**Status:** shipped: C as the layout, in two looks, Modern (C1, blue sidebar) and Retro (C3, with A's colours and
type), switchable in the settings ([design](../superpowers/specs/2026-11-29-ui-redesign-design.md)). B stays a road
not taken; [c1-c3.html](c1-c3.html) is the final mockup.

## A. Back then

![A flat message list under a dark blue top bar](../../screenshots/ui-directions/a-back-then.png)

Facebook around 2011, drawn from memory rather than from a reference: blue top bar, square pictures, a flat message
list without bubbles. Right column with the people and the months to jump to. Avatars are square tile patterns.

- For: the most nostalgic and the most compact.
- Against: looks dated on purpose; your own messages stand out less.

## B. Messenger today

![Bubbles in a centred column, an icon bar on the left and chat details on the right](../../screenshots/ui-directions/b-messenger-today.png)

A current chat app: slim icon bar instead of the header, bubbles in a narrow centred column, a details panel with
activity, people and photos. Avatars are circles with one large soft shape.

- For: familiar and clean.
- Against: little character of its own; the details panel has to hide in narrow windows.

## C. Time capsule

![Chats grouped by year, a transcript, and a month-by-month rail](../../screenshots/ui-directions/c-time-capsule.png)

Time is the layout: chats are grouped under the year they were last active, and a month-by-month activity rail beside
the chat replaces the timeline bar and the date field. Messages read as a transcript. Avatars are rings.

- For: the best for looking back, which is what a time capsule is for.
- Against: the least like Facebook; avatar colours are close to each other, so people are harder to tell apart.

## Also suggested, not drawn

B's look with C's navigation by time: bubbles and icon bar, year headings and the month rail in place of B's details
panel, with people and photos reached from the chat header.
