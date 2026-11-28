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
  path: "/tmp/capsule", available: true, imports: 0, report, copiedUtc: null, copiedTo: null,
  steps: ids.map((id) => ({ id, done: id === "request-regular", automatic: id === "request-regular" || id === "second-copy" })),
};

function renderGuide(onTick = vi.fn()) {
  return render(<Guide t={t} capsule={capsule} busy={false} onTick={onTick} onChooseFiles={vi.fn()} onExport={vi.fn()} />);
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
    const { container } = renderGuide();
    expect(step(container, "request-regular").querySelector("input[type=checkbox]")).toBeNull();
    expect(step(container, "second-copy").querySelector("input[type=checkbox]")).toBeNull();
    expect(step(container, "check-report").querySelector("input[type=checkbox]")).not.toBeNull();
  });

  it("reports a tick", () => {
    const onTick = vi.fn();
    const { container } = renderGuide(onTick);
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
    render(<Report t={t} report={{ ...report, htmlImports: 1, attachments: 5, missingAttachments: 2 }} />);
    expect(screen.getByText(t("warnHtml"))).toBeTruthy();
    expect(screen.getByText(t("warnMissing", { count: 2 }))).toBeTruthy();
    expect(screen.getByText(t("provisional"))).toBeTruthy();
  });
});

describe("texts", () => {
  it("exist in German for every English key", () => {
    expect(Object.keys(messages.de).sort()).toEqual(Object.keys(messages.en).sort());
    expect(Object.values(messages.de).every((v) => v.length > 0)).toBe(true);
  });
});
