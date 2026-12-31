import { test, expect } from "@playwright/test";
import { getDocument } from "pdfjs-dist/legacy/build/pdf.mjs";
import { readFile } from "node:fs/promises";
const login = async (p, user) => {
  await p.goto("/");
  await p.getByLabel("Username").fill(user);
  await p
    .getByLabel("Password")
    .fill(process.env.DemoPassword || "School2026!");
  await p.getByRole("button", { name: "Sign in" }).click();
  await expect(p.locator("article h1")).toBeVisible();
};
test("Household history, linked accounts and PDF", async ({ page }) => {
  await page.setViewportSize({ width: 768, height: 1024 });
  await login(page, "parent");
  await expect(page.locator(".children section")).toHaveCount(2);
  await expect(page.locator("article")).toContainText("Hana Bekele");
  await expect(page.locator("article")).toContainText("Abel Bekele");
  await expect(page.locator("article")).not.toContainText("Sara Girma");
  await page.getByRole("link", { name: "Invoices", exact: true }).click();
  await page.getByRole("button", { name: "Details" }).first().click();
  const dialog = page.locator("dialog");
  for (const field of [
    "Tuition",
    "Books",
    "Discounts",
    "Paid",
    "Outstanding",
    "Due",
  ])
    await expect(dialog).toContainText(field);
  await page.keyboard.press("Escape");
  await page.getByRole("link", { name: "Payments", exact: true }).click();
  for (const field of ["Date", "Method", "Amount", "Receipt", "RCT-", "Valid"])
    await expect(page.locator("table")).toContainText(field);
  const pending = page.waitForEvent("download");
  await page.getByRole("button", { name: "PDF" }).first().click();
  const pdf = await getDocument({
    data: new Uint8Array(await readFile(await (await pending).path())),
    verbosity: 0,
  }).promise;
  expect(pdf.numPages).toBe(1);
  const receipt = (await (await pdf.getPage(1)).getTextContent()).items
    .map((x) => x.str)
    .join(" ");
  expect(receipt).toMatch(/(Hana|Abel) Bekele/);
  expect(
    await page.evaluate(() => document.body.scrollWidth),
  ).toBeLessThanOrEqual(768);
});
test("New unlinked student account, password change and empty history", async ({
  page,
}) => {
  const name = "learner" + Date.now();
  await login(page, "admin");
  await page
    .locator("nav")
    .getByRole("link", { name: "User accounts" })
    .click();
  await page.getByRole("button", { name: "Add record" }).click();
  const dialog = page.locator("dialog");
  await dialog.getByLabel("Username").fill(name);
  await dialog.getByLabel("Full name").fill("New learner");
  await dialog.getByLabel("Role").selectOption("Student");
  await dialog.getByLabel("Initial password").fill("DemoUser123");
  await dialog.getByRole("button", { name: "Save" }).click();
  await expect(dialog).toHaveCount(0);
  await page.getByLabel("Search User accounts").fill(name);
  await expect(page.locator("tbody")).toContainText(name);
  await page.getByRole("button", { name: "Sign out" }).click();
  await page.getByLabel("Username").fill(name);
  await page.getByLabel("Password").fill("DemoUser123");
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page.locator("article")).toContainText("No students linked");
  await page.getByRole("link", { name: "Payments" }).click();
  await expect(page.locator("article")).toContainText("No matching records");
  await page.getByRole("button", { name: "Change password" }).click();
  await dialog.getByLabel("Current password").fill("DemoUser123");
  await dialog
    .getByLabel("New password", { exact: false })
    .fill("ChangedUser123");
  await dialog.getByRole("button", { name: "Save" }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.locator("[role=status]")).toContainText("Saved");
});
