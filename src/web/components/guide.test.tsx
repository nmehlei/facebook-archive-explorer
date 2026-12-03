import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { Guide } from "./Guide";
import { Report } from "./Report";
import { messages, translator } from "@/lib/i18n";
import type { Capsule, ImportReport } from "@/lib/types";

afterEach(cleanup);

const t = translator("en");
const report: ImportReport = {
  chats: 0, messages: 0, messagesPerYear: {}, first: null, last: null, attachments: 0, missingAttachments: 0,
  remoteReferences: 0, unreadableFiles: 0, skippedRecords: 0, skippedEntries: 0, htmlImports: 0, unreadImports: 0, imports: [],
};
const ids = ["request-regular", "request-e2ee", "save-files", "add-files", "check-report", "second-copy"] as const;
const capsule: Capsule = {
  path: "/tmp/capsule", available: true, imports: 0, report, copiedUtc: null, copiedTo: null, generation: 1,
  steps: ids.map((id) => ({ id, done: id === "request-regular", automatic: id === "request-regular" || id === "second-copy" })),
};

function renderGuide(onTick = vi.fn(), imports = 0) {
  return render(<Guide t={t} locale="en-GB" capsule={{ ...capsule, imports }} busy={false} onTick={onTick} onChooseFiles={vi.fn()} onExport={vi.fn()} />);
}

const step = (container: HTMLElement, id: string) => container.querySelector(`[data-step="${id}"]`) as HTMLElement;

describe("guide", () => {
  it("shows the six steps in order with their state", () => {
    const { container } = renderGuide();
    const steps = [...container.querySelectorAll("[data-step]")];
    expect(steps.map((s) => s.getAttribute("data-step"))).toEqual([...ids]);
    expect(step(container, "request-regular").dataset.done).toBe("true");
    expect(step(container, "add-files").dataset.done).toBe("false");
  });

  it("offers a tick box only for steps the capsule cannot prove", () => {
    const { container } = renderGuide(vi.fn(), 1);
    expect(step(container, "request-regular").querySelector("input[type=checkbox]")).toBeNull();
    expect(step(container, "second-copy").querySelector("input[type=checkbox]")).toBeNull();
    expect(step(container, "check-report").querySelector("input[type=checkbox]")).not.toBeNull();
  });

  it("asks to check the report only once something has arrived", () => {
    expect(step(renderGuide().container, "check-report").querySelector("input[type=checkbox]")).toBeNull();
  });

  it("reports a tick", () => {
    const onTick = vi.fn();
    const { container } = renderGuide(onTick, 1);
    fireEvent.click(step(container, "check-report").querySelector("input[type=checkbox]")!);
    expect(onTick).toHaveBeenCalledWith("check-report", true);
  });

  it("opens Meta only on click, without a referrer", () => {
    renderGuide();
    for (const link of screen.getAllByRole("link")) {
      expect(link.getAttribute("target")).toBe("_blank");
      expect(link.getAttribute("rel")).toBe("noreferrer");
      expect(link.getAttribute("href")).toMatch(/^https:\/\//);
    }
  });

  it("will not copy without a target folder", () => {
    renderGuide();
    expect((screen.getByRole("button", { name: t("makeCopy") }) as HTMLButtonElement).disabled).toBe(true);
  });
});

describe("report", () => {
  it("warns about an HTML download and missing attachments", () => {
    render(<Report t={t} locale="en-GB" report={{ ...report, htmlImports: 1, attachments: 5, missingAttachments: 2 }} />);
    expect(screen.getByText(t("warnHtml"))).toBeTruthy();
    expect(screen.getByText(t("warnMissing", { count: 2 }))).toBeTruthy();
    expect(screen.queryByText(/tried with one real download/)).toBeNull();
  });
});

describe("report per download", () => {
  it("shows what each download covers", () => {
    const imports = [{ id: "1", kind: "regular" as const, chats: 2, messages: 9, first: "2012-03-01T00:00:00Z", last: "2019-01-02T00:00:00Z" }];
    const { container } = render(<Report t={t} locale="en-GB" report={{ ...report, imports }} />);
    expect(container.textContent).toContain("01/03/2012 – 02/01/2019");
    expect(container.textContent).toContain(t("kind_regular"));
  });
});

describe("texts", () => {
  it("exist in German for every English key", () => {
    expect(Object.keys(messages.de).sort()).toEqual(Object.keys(messages.en).sort());
    expect(Object.values(messages.de).every((v) => v.length > 0)).toBe(true);
  });
});
