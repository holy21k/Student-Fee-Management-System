import { defineConfig } from "@playwright/test";
export default defineConfig({
  testDir: "./tests",
  timeout: 120000,
  workers: 1,
  reporter: "list",
  use: {
    actionTimeout: 8000,
    baseURL: "http://127.0.0.1:5193",
    browserName: process.env.PW_CHANNEL === "firefox" ? "firefox" : "chromium",
    channel: process.env.PW_CHANNEL === "firefox" ? undefined : process.env.PW_CHANNEL || "chrome",
    viewport: { width: 1440, height: 920 },
    screenshot: "only-on-failure",
  },
});
