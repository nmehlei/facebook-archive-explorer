import { defineConfig, devices } from "@playwright/test";

// End-to-end tests run the real program against invented downloads (never real data).
// EXPLORER_BIN: path to a published binary (required).
export default defineConfig({
  testDir: "./e2e",
  fullyParallel: false,
  workers: 1,
  reporter: process.env.CI ? [["list"], ["html", { open: "never" }]] : "list",
  use: { trace: "retain-on-failure" },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"], locale: "en-US" } }],
});
