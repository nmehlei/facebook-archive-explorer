import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { DateField } from "./DateField";
import { Report } from "./Report";
import { SettingsDialog } from "./SettingsDialog";
import { translator } from "@/lib/i18n";
import type { ImportReport } from "@/lib/types";

afterEach(cleanup);
const t = translator("en");

function open(patch = {}) {
  const onChange = vi.fn();
  const onClose = vi.fn();
  render(
    <SettingsDialog t={t} preferences={{ theme: "auto", language: null, dates: "auto", design: "modern", ...patch }} uiLocale="en" browserLocale="de-DE" onChange={onChange} onClose={onClose} />,
  );
  return { onChange, onClose };
}

describe("settings", () => {
  it("chooses the look, each with a small preview", () => {
    const { onChange } = open();

    expect((screen.getByRole("radio", { name: t("designModern") }) as HTMLInputElement).checked).toBe(true);
    expect(document.querySelectorAll("[data-preview]")).toHaveLength(2);
    expect(document.querySelector("[data-preview='retro']")?.getAttribute("data-design")).toBe("retro"); // drawn in its own colours
    fireEvent.click(screen.getByRole("radio", { name: t("designRetro") }));

    expect(onChange).toHaveBeenCalledWith({ theme: "auto", language: null, dates: "auto", design: "retro" });
  });

  it("names the looks in German", () => {
    render(<SettingsDialog t={translator("de")} preferences={{ theme: "auto", language: "de", dates: "auto", design: "retro" }} uiLocale="de" browserLocale="de-DE" onChange={vi.fn()} onClose={vi.fn()} />);

    expect(screen.getByText("Aussehen")).toBeTruthy();
    expect((screen.getByRole("radio", { name: "Retro" }) as HTMLInputElement).checked).toBe(true);
  });

  it("chooses light, dark or automatic", () => {
    const { onChange } = open();

    expect((screen.getByRole("radio", { name: t("themeAuto") }) as HTMLInputElement).checked).toBe(true);
    fireEvent.click(screen.getByRole("radio", { name: t("themeDark") }));

    expect(onChange).toHaveBeenCalledWith({ theme: "dark", language: null, dates: "auto", design: "modern" });
  });

  it("chooses the language, each with its flag", () => {
    const { onChange } = open();

    expect((screen.getByRole("radio", { name: "English" }) as HTMLInputElement).checked).toBe(true);
    expect(screen.getAllByRole("radio", { name: /^(English|Deutsch|Español|Français|Italiano|Nederlands)$/ }).map((r) => (r as HTMLInputElement).name === "language" && r.parentElement?.textContent)).toEqual(["English", "Deutsch", "Español", "Français", "Italiano", "Nederlands"]);
    expect(document.querySelectorAll("[data-flag]")).toHaveLength(6);
    fireEvent.click(screen.getByRole("radio", { name: "Deutsch" }));
    expect(onChange).toHaveBeenLastCalledWith({ theme: "auto", language: "de", dates: "auto", design: "modern" });
    fireEvent.click(screen.getByRole("radio", { name: "Français" }));
    expect(onChange).toHaveBeenLastCalledWith({ theme: "auto", language: "fr", dates: "auto", design: "modern" });
  });

  it("chooses the date layout and shows what automatic means here", () => {
    const { onChange } = open();
    const select = screen.getByLabelText(t("dateLayout"));

    expect(select.textContent).toContain("31.12.2024");
    fireEvent.change(select, { target: { value: "en-US" } });

    expect(onChange).toHaveBeenCalledWith({ theme: "auto", language: null, dates: "en-US", design: "modern" });
  });

  it("closes on Escape and with its button", () => {
    const { onClose } = open();

    fireEvent.keyDown(window, { key: "Escape" });
    fireEvent.click(screen.getByRole("button", { name: t("close") }));

    expect(onClose).toHaveBeenCalledTimes(2);
  });
});

describe("date field", () => {
  it("reports a complete date typed in the chosen layout, and its removal", () => {
    const onChange = vi.fn();
    render(<DateField label="From" locale="de-DE" language="de" onChange={onChange} />);
    const field = screen.getByLabelText("From") as HTMLInputElement;

    expect(field.placeholder).toBe("TT.MM.JJJJ");
    fireEvent.change(field, { target: { value: "17.5.20" } });
    expect(onChange).not.toHaveBeenCalled();
    fireEvent.change(field, { target: { value: "17.5.2020" } });
    fireEvent.change(field, { target: { value: "" } });

    expect(onChange.mock.calls).toEqual([["2020-05-17"], [""]]);
  });
});

describe("import report", () => {
  it("shows its dates and numbers in the chosen layout", () => {
    const report: ImportReport = {
      chats: 1, messages: 1234, messagesPerYear: {}, first: "2010-08-27T10:00:00+00:00", last: "2025-08-27T10:00:00+00:00", attachments: 0,
      missingAttachments: 0, remoteReferences: 0, unreadableFiles: 0, skippedRecords: 0, skippedEntries: 0, htmlImports: 0, unreadImports: 0, imports: [],
    };
    const { container } = render(<Report t={t} locale="de-DE" report={report} />);

    expect(container.textContent).toContain("27.08.2010");
    expect(container.textContent).toContain("1.234");
  });
});
