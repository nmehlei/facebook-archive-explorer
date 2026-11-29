import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { MonthRail } from "./MonthRail";
import { translator } from "@/lib/i18n";
import { monthStart } from "@/lib/timeline";

afterEach(cleanup);
const t = translator("en");
const days = [
  { day: "2014-02-03", count: 5 },
  { day: "2014-02-10", count: 5 },
  { day: "2014-05-01", count: 20 },
  { day: "2015-01-02", count: 10 },
];
const show = (current: string | null = null, onJump = vi.fn()) =>
  render(<MonthRail t={t} locale="en" days={days} current={current} onJump={onJump} />);

describe("month rail", () => {
  it("lists months under their years, newest first", () => {
    show();

    expect(screen.getAllByRole("heading", { level: 4 }).map((h) => h.textContent)).toEqual(["2015", "2014"]);
    expect(screen.getAllByRole("button").map((b) => b.getAttribute("aria-label")?.split(" · ")[0])).toEqual(["January 2015", "May 2014", "February 2014"]);
  });

  it("jumps to the start of the month that is clicked", () => {
    const onJump = vi.fn();
    show(null, onJump);

    fireEvent.click(screen.getByRole("button", { name: /^May 2014/ }));

    expect(onJump).toHaveBeenCalledWith(monthStart("2014-05"), "2014-05");
  });

  it("marks the current month", () => {
    show("2014-05");

    expect(screen.getByRole("button", { name: /^May 2014/ }).getAttribute("aria-current")).toBe("true");
    expect(screen.getByRole("button", { name: /^January 2015/ }).getAttribute("aria-current")).toBeNull();
  });

  it("scales the bars to the busiest month, never below a sliver", () => {
    show();
    const width = (name: RegExp) => (screen.getByRole("button", { name }).querySelector("[data-bar]") as HTMLElement).style.width;

    expect([width(/^May 2014/), width(/^January 2015/), width(/^February 2014/)]).toEqual(["100%", "50%", "50%"]);
  });

  it("keeps a month with a single message visible next to a huge one", () => {
    const { container } = render(<MonthRail t={t} locale="en" days={[{ day: "2014-01-01", count: 1 }, { day: "2014-02-01", count: 5000 }]} current={null} onJump={vi.fn()} />);

    expect((container.querySelector("button[aria-label^='January'] [data-bar]") as HTMLElement).style.width).toBe("8%");
  });

  it("shows nothing for a chat without days", () => {
    const { container } = render(<MonthRail t={t} locale="en" days={[]} current={null} onJump={vi.fn()} />);

    expect(container.firstChild).toBeNull();
  });
});
