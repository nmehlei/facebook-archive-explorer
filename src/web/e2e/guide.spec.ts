import { expect, test } from "@playwright/test";
import { execFileSync, spawn, type ChildProcess } from "node:child_process";
import { existsSync, mkdtempSync, rmSync } from "node:fs";
import os from "node:os";
import path from "node:path";

const root = path.resolve(import.meta.dirname, "../../..");
let home: string;
let program: ChildProcess;
let url: string;

test.beforeAll(async () => {
  test.setTimeout(180_000);
  const binary = process.env.EXPLORER_BIN;
  if (!binary) {
    throw new Error("set EXPLORER_BIN to a published binary");
  }
  // a throw-away home folder: the program must not see or write anything of the real one
  home = mkdtempSync(path.join(os.tmpdir(), "fae-e2e-"));
  execFileSync("dotnet", ["run", "--project", path.join(root, "src/DemoArchive"), "-c", "Release", "--", path.join(home, "Downloads")]);
  program = spawn(binary, ["--no-browser"], {
    env: { ...process.env, HOME: home, CFFIXED_USER_HOME: home, USERPROFILE: home, XDG_CONFIG_HOME: path.join(home, ".config") },
  });
  url = await new Promise<string>((resolve, reject) => {
    let output = "";
    program.stdout!.on("data", (chunk) => {
      output += chunk;
      const match = output.match(/open: (\S+)/);
      if (match) {
        resolve(match[1]!);
      }
    });
    program.on("exit", (code) => reject(new Error(`the program ended with ${code}`)));
  });
});

test.afterAll(() => {
  program?.kill();
  rmSync(home, { recursive: true, force: true });
});

test("from nothing to a capsule with a second copy", async ({ page }) => {
  const errors: string[] = [];
  page.on("console", (message) => message.type() === "error" && errors.push(message.text()));
  const external: string[] = [];
  page.on("request", (request) => !request.url().startsWith(new URL(url).origin) && external.push(request.url()));

  await page.goto(url);
  await expect(page).not.toHaveURL(/token=/);
  const folder = page.getByLabel("Capsule folder");
  await expect(folder).toHaveValue(path.join(home, "Facebook Capsule"));
  await page.getByRole("button", { name: "Create or open this capsule" }).click();

  await expect(page.locator("[data-step]")).toHaveCount(6);
  await expect(page.locator('[data-step="request-regular"] details')).toHaveAttribute("open", "");
  await page.screenshot({ path: "test-results/guide-start.png", fullPage: true });

  await page.locator('[data-step="add-files"] summary').click();
  await page.getByRole("button", { name: "Choose files…" }).click();
  const dialog = page.getByRole("dialog");
  for (const name of ["facebook-demo-part-1.zip", "facebook-demo-part-2.zip", "messages-demo.zip"]) {
    await dialog.getByRole("checkbox", { name }).check();
  }
  await dialog.getByRole("button", { name: "Add to capsule" }).click();
  await expect(page.getByRole("status")).toHaveText("Your files are in the capsule.", { timeout: 30_000 });
  for (const id of ["request-regular", "request-e2ee", "save-files", "add-files"]) {
    await expect(page.locator(`[data-step="${id}"]`)).toHaveAttribute("data-done", "true");
  }

  const check = page.locator('[data-step="check-report"]');
  await expect(check.locator(".report")).toContainText("2014");
  await page.screenshot({ path: "test-results/guide-report.png", fullPage: true });
  // the box follows what the program has saved, so click and wait rather than check()
  await check.getByRole("checkbox").click();
  await expect(check).toHaveAttribute("data-done", "true");

  const copy = path.join(home, "backup", "capsule");
  await page.getByLabel("New folder for the copy").fill(copy);
  await page.getByRole("button", { name: "Copy and verify" }).click();
  await expect(page.locator('[data-step="second-copy"]')).toHaveAttribute("data-done", "true", { timeout: 30_000 });
  expect(existsSync(path.join(copy, "checksums.sha256"))).toBe(true);

  await expect(page.getByText("This capsule has no kit yet.")).toBeVisible();
  await page.getByRole("button", { name: "Add the capsule kit…" }).click();
  await expect(page.getByRole("dialog", { name: "Choose the capsule kit" })).toBeVisible();
  await page.getByRole("dialog").getByRole("button", { name: "Cancel" }).click();

  await page.getByRole("button", { name: "Check capsule" }).click();
  await expect(page.getByRole("status")).toHaveText("All files are intact.", { timeout: 30_000 });

  // reload keeps working, in German, on a phone-sized screen
  await page.reload();
  await page.getByRole("button", { name: "Settings" }).click();
  await page.getByRole("radio", { name: "Deutsch" }).check();
  await page.keyboard.press("Escape");
  await page.getByRole("tab", { name: "Einrichtung" }).click(); // with chats in the capsule the page opens on them
  await expect(page.locator("[data-step]")).toHaveCount(6);
  await page.setViewportSize({ width: 390, height: 844 });
  await page.emulateMedia({ colorScheme: "dark" });
  await page.screenshot({ path: "test-results/guide-phone-dark.png", fullPage: true });
  // the language is saved: back to English for the tests that follow
  await page.getByRole("button", { name: "Einstellungen" }).click();
  await page.getByRole("radio", { name: "English" }).check();

  expect(errors).toEqual([]);
  expect(external).toEqual([]);
});

test("read the chats: list, search, timeline and a photo", async ({ page }) => {
  const errors: string[] = [];
  page.on("console", (message) => message.type() === "error" && errors.push(message.text()));
  const external: string[] = [];
  // blob: and data: are the page's own memory, not the network
  page.on("request", (request) => !/^(blob|data):/.test(request.url()) && !request.url().startsWith(new URL(url).origin) && external.push(request.url()));

  await page.goto(url);
  // the capsule from the guide test holds data now: the chats open first
  await expect(page.getByRole("tab", { name: "Chats" })).toHaveAttribute("aria-selected", "true");
  const list = page.locator(".chatlist");
  await expect(list.locator("button.chat")).toHaveCount(3);

  await list.getByRole("button", { name: /Mara Muster/ }).first().click();
  await expect(page.getByText("Grüße vom Meer 👍")).toBeVisible();
  await expect(page.locator(".day").first()).toBeVisible();
  await expect(page.locator(".turn.mine").first()).toBeVisible(); // "me" comes from the download's profile
  await expect(page.locator(".att.picture, .att.sticker").first()).toBeVisible(); // the photo, shown from the capsule
  await expect(page.locator(".rail .mo").first()).toBeVisible();
  await page.screenshot({ path: "test-results/viewer-chat.png", fullPage: true });
  await page.emulateMedia({ colorScheme: "dark" });
  await page.screenshot({ path: "test-results/viewer-chat-dark.png", fullPage: true });
  await page.emulateMedia({ colorScheme: "light" });

  await page.getByRole("button", { name: "Settings" }).click();
  const settings = page.getByRole("dialog");
  await page.screenshot({ path: "test-results/settings.png" });
  await settings.getByRole("radio", { name: "Dark" }).check();
  await settings.getByLabel("Date layout").selectOption("de-DE");
  await page.keyboard.press("Escape");
  await expect(page.locator("html")).toHaveAttribute("data-theme", "dark");
  await expect(page.locator(".chat-date").first()).toHaveText(/^\d{2}\.\d{2}\.\d{4}$/);
  await page.reload(); // kept by the program, not by the browser
  await expect(page.locator("html")).toHaveAttribute("data-theme", "dark");
  await page.locator(".chatlist").getByRole("button", { name: /Mara Muster/ }).first().click();
  await expect(page.locator(".msg").first()).toBeVisible();
  const background = () => page.evaluate(() => getComputedStyle(document.body).backgroundColor);
  expect(await background()).toBe("rgb(24, 25, 26)");
  await page.screenshot({ path: "test-results/viewer-chosen-dark.png", fullPage: true });
  await page.getByRole("button", { name: "Settings" }).click();
  await page.getByRole("radio", { name: "Light" }).check();
  await page.emulateMedia({ colorScheme: "dark" }); // a chosen theme wins over the system's
  expect(await background()).toBe("rgb(240, 242, 245)");
  await page.getByRole("radio", { name: "Automatic" }).check();
  expect(await background()).toBe("rgb(24, 25, 26)");
  await page.emulateMedia({ colorScheme: "light" });
  expect(await background()).toBe("rgb(240, 242, 245)");
  await page.keyboard.press("Escape");

  await page.getByRole("tab", { name: "Search" }).click();
  await page.getByRole("searchbox", { name: "Search all chats" }).fill("meer");
  await page.getByRole("button", { name: "Search", exact: true }).click();
  await expect(page.locator(".hits mark")).toHaveText("Meer");
  await page.locator(".hit").first().click();
  await expect(page.locator(".msg.marked")).toContainText("Grüße vom Meer");

  await page.getByRole("button", { name: "Photos and videos" }).click();
  await page.locator(".gallery .thumb").first().click();
  await expect(page.getByRole("dialog").locator("img")).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(page.getByRole("dialog")).toHaveCount(0);

  await page.setViewportSize({ width: 390, height: 844 });
  await page.emulateMedia({ colorScheme: "dark" });
  await page.screenshot({ path: "test-results/viewer-phone-dark.png", fullPage: true });

  expect(errors).toEqual([]);
  expect(external).toEqual([]);
});

test("without the token there is nothing to see", async ({ page }) => {
  await page.goto(new URL(url).origin);

  await expect(page.getByRole("alert").first()).toContainText("link the program printed");
  await expect(page.locator("[data-step]")).toHaveCount(0);
});

// Reads the colours the browser really draws. Runs in the page, so it must not use anything from this file.
function lowContrast(): string[] {
  const parse = (value: string) => (value.match(/[\d.]+/g) ?? []).map(Number);
  const luminance = (rgb: number[]) => {
    const [lr, lg, lb] = rgb.slice(0, 3).map((c) => { const x = c / 255; return x <= 0.03928 ? x / 12.92 : ((x + 0.055) / 1.055) ** 2.4; });
    return 0.2126 * lr! + 0.7152 * lg! + 0.0722 * lb!;
  };
  const backgroundOf = (element: Element): number[] => {
    for (let e: Element | null = element; e; e = e.parentElement) {
      const colour = parse(getComputedStyle(e).backgroundColor);
      if ((colour[3] ?? 1) > 0.9) return colour.slice(0, 3);
    }
    return [255, 255, 255];
  };
  const failing: string[] = [];
  for (const selector of [".msg .text", ".turn .sender", ".turn .head .time", ".chat-title", ".chat-preview", ".year", ".chat.current .chat-title", ".chat.current .chat-preview", ".rail .mo em", ".chathead h2", ".side .tabs button"]) {
    const element = document.querySelector(selector);
    if (!element) { failing.push(`${selector}: not found`); continue; }
    const foreground = parse(getComputedStyle(element).color);
    const [a, b] = [luminance(foreground), luminance(backgroundOf(element))].sort((x, y) => y - x);
    const ratio = (a! + 0.05) / (b! + 0.05);
    if (ratio < 4.5) failing.push(`${selector}: ${ratio.toFixed(2)}`);
  }
  return failing;
}

test("both looks in light and dark: nothing sideways, text readable", async ({ page }) => {
  test.setTimeout(180_000);
  await page.goto(url);
  const overflow = () => page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  for (const [design, theme] of [["modern", "light"], ["modern", "dark"], ["retro", "light"], ["retro", "dark"]] as const) {
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.getByRole("button", { name: "Settings" }).click();
    const dialog = page.getByRole("dialog");
    await dialog.getByRole("radio", { name: design === "modern" ? "Modern" : "Retro", exact: true }).check();
    await dialog.getByRole("radio", { name: theme === "dark" ? "Dark" : "Light", exact: true }).check();
    await page.keyboard.press("Escape");
    await expect(page.locator("html")).toHaveAttribute("data-design", design);
    await page.locator(".chatlist").getByRole("button", { name: /Mara Muster/ }).first().click();
    await expect(page.locator(".msg .text").first()).toBeVisible();
    await page.screenshot({ path: `test-results/look-${design}-${theme}.png` });
    expect(await page.evaluate(lowContrast), `${design} ${theme}`).toEqual([]);

    await page.setViewportSize({ width: 375, height: 800 });
    await expect(page.locator(".msg .text").first()).toBeVisible();
    expect(await overflow(), "chat at 375 px").toBeLessThanOrEqual(0);
    await page.screenshot({ path: `test-results/look-${design}-${theme}-phone-chat.png` });
    await page.getByRole("button", { name: /Back/ }).click();
    await expect(page.locator(".chatlist")).toBeVisible();
    expect(await overflow(), "list at 375 px").toBeLessThanOrEqual(0);
    await page.screenshot({ path: `test-results/look-${design}-${theme}-phone-list.png` });
    await page.getByRole("tab", { name: "Setup" }).click();
    await expect(page.locator("[data-step]").first()).toBeVisible();
    expect(await overflow(), "setup at 375 px").toBeLessThanOrEqual(0);
    await page.screenshot({ path: `test-results/look-${design}-${theme}-phone-setup.png` });
    await page.getByRole("tab", { name: "Chats" }).click();
  }
});
