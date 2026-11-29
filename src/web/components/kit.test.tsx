import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { FilePicker } from "./FilePicker";
import { KitCard } from "./KitCard";
import { translator } from "@/lib/i18n";

afterEach(cleanup);
const t = translator("en");

describe("capsule kit card", () => {
  it("says that the capsule has no kit yet, where to get it, and offers to add it", () => {
    const onAdd = vi.fn();
    render(<KitCard t={t} kits={[]} busy={false} onAdd={onAdd} />);

    expect(screen.getByText(t("kitNone"))).toBeTruthy();
    expect(screen.getByRole("link").getAttribute("href")).toBe("https://github.com/nmehlei/facebook-archive-explorer/releases");
    fireEvent.click(screen.getByRole("button", { name: t("kitAdd") }));
    expect(onAdd).toHaveBeenCalled();
  });

  it("names the kits the capsule holds", () => {
    render(<KitCard t={t} kits={["facebook-archive-explorer-1.0.0-capsule-kit.zip"]} busy={false} onAdd={vi.fn()} />);

    expect(screen.getByText("facebook-archive-explorer-1.0.0-capsule-kit.zip")).toBeTruthy();
    expect(screen.queryByText(t("kitNone"))).toBeNull();
  });
});

describe("file picker for one file", () => {
  it("takes exactly one file, not a folder", async () => {
    const onImport = vi.fn();
    const load = vi.fn().mockResolvedValue({
      dir: "/d", parent: null,
      entries: [{ name: "a.zip", path: "/d/a.zip", folder: false, bytes: 1 }, { name: "b.zip", path: "/d/b.zip", folder: false, bytes: 1 }],
    });
    render(<FilePicker t={t} load={load} single={{ title: t("kitPickerTitle"), hint: t("kitPickerHint") }} onImport={onImport} onClose={vi.fn()} />);

    await waitFor(() => expect(screen.getByText("a.zip")).toBeTruthy());
    fireEvent.click(screen.getByLabelText(/a\.zip/));
    fireEvent.click(screen.getByLabelText(/b\.zip/));
    fireEvent.click(screen.getByRole("button", { name: t("add") }));

    expect(onImport).toHaveBeenCalledWith(["/d/b.zip"]);
    expect(screen.queryByText(t("addFolder"))).toBeNull();
  });
});
