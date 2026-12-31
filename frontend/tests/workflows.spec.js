import { test, expect } from "@playwright/test";
import { getDocument } from "pdfjs-dist/legacy/build/pdf.mjs";
import { readFile } from "node:fs/promises";
const tag = Date.now().toString().slice(-8),
  pw = process.env.DemoPassword || "School2026!";
const button = (p, name) => p.getByRole("button", { name, exact: true });
const field = (p, name) => p.getByLabel(name, { exact: true });
const go = async (p, name) =>
  p.locator("nav").getByRole("link", { name, exact: true }).click();
const sign = async (p, user, password = pw) => {
  await p.goto("/");
  await field(p, "Username").fill(user);
  await field(p, "Password").fill(password);
  await button(p, "Sign in").click();
  await expect(p.locator("article h1")).toBeVisible();
};
async function save(p, label = "Save") {
  await button(p.locator("dialog"), label).click();
  await expect(p.locator("dialog")).toHaveCount(0);
  await expect(p.locator("[role=status]")).toHaveText(
    /Saved|issued|Payment recorded/,
  );
}
async function add(p, page, values) {
  await go(p, page);
  await button(p, "Add record").click();
  for (const [name, value] of Object.entries(values)) {
    const f = field(p.locator("dialog"), name);
    if (typeof value === "string") await f.fill(value);
    else await f.selectOption(value);
  }
  await save(p);
}
const row = (p, name) =>
  p.locator("tbody tr").filter({ hasText: name }).first();
const select = async (p, name, label) => field(p, name).selectOption({ label });
test("A–E • enrollment, billing, settlement, household review, reporting", async ({
  page: p,
}) => {
  const errors = [];
  p.on("pageerror", (e) => errors.push(e.message));
  p.on("console", (m) => {
    if (m.type() === "error") errors.push(m.text());
  });
  const year = "Year " + tag,
    grade = "Grade " + tag,
    student = "Aster " + tag,
    parent = "home" + tag,
    fee = "Tuition " + tag,
    term = year + " · Term 1";
  await sign(p, "admin");
  await expect(
    p.getByRole("heading", { name: "School overview" }),
  ).toBeVisible();
  await add(p, "Academic years", {
    Name: year,
    "Start date": "2026-01-01",
    "End date": "2026-12-31",
    "Make current": { label: "No" },
  });
  await add(p, "Grades", { Name: grade });
  await add(p, "Sections", { Grade: { label: grade }, Name: "A" });
  await go(p, "Students");
  await button(p, "Add record").click();
  await button(p, "Save").click();
  await expect(field(p, "Full name")).toBeFocused();
  await p.keyboard.press("Escape");
  await add(p, "Students", {
    "Full name": student,
    Gender: { label: "Female" },
    "Date of birth": "2015-02-01",
    Grade: { label: grade },
    Section: { label: "A" },
  });
  const number = await row(p, student).locator("td").first().innerText();
  await field(p, "Search Students").fill(tag.slice(0, 6));
  await expect(row(p, student)).toContainText(number);
  await add(p, "Parents", {
    "Full name": "Parent " + tag,
    Username: parent,
    Phone: "0900000000",
    "Students · Ctrl to select several": { label: number + " · " + student },
    "Initial password": pw,
  });
  await add(p, "Fee types", { Name: fee });
  await add(p, "Fee items", {
    Grade: { label: grade },
    "Academic year and term": { label: term },
    "Fee type": { label: fee },
    "Amount (ETB)": "1500",
    "Due date": "2026-03-02",
  });
  await sign(p, "finance");
  await go(p, "Student accounts");
  await field(p, "Search Student accounts").fill(number);
  await row(p, student).getByRole("link", { name: "Statement" }).click();
  await expect(p.locator("article")).toContainText("No activity yet.");
  await go(p, "Invoices");
  await button(p, "Generate invoices").click();
  await select(p, "Academic year and term", term);
  await select(p.locator("dialog"), "Grade", grade);
  await button(p, "Preview").click();
  await expect(p.locator("dialog")).toContainText("1 eligible");
  await save(p, "Issue invoices");
  await field(p, "Search Invoices").fill(student);
  const invoice = row(p, student);
  await button(invoice, "Discount").click();
  await select(p, "Type", "Percentage");
  await field(p, "Fixed ETB or percentage").fill("10");
  await field(p, "Reason").fill("Scholarship");
  await save(p);
  await expect(invoice).toContainText("1350.00");
  await button(invoice, "Pay").click();
  await field(p, "Amount (ETB)").fill("500");
  await save(p, "Save payment");
  await expect(invoice).toContainText("850.00");
  await go(p, "Payments");
  await field(p, "Search Payment history").fill(student);
  const downloaded = p.waitForEvent("download");
  await button(row(p, student), "PDF").click();
  const file = await downloaded;
  const pdf = await getDocument({
    data: new Uint8Array(await readFile(await file.path())),
    verbosity: 0,
  }).promise;
  const text = (await (await pdf.getPage(1)).getTextContent()).items
    .map((i) => i.str)
    .join(" ");
  for (const expected of [
    student,
    number,
    "RCT-",
    "500.00",
    "850.00",
    "INV-",
    "Cash",
    "Dawit Alemu",
    "School Fee Management",
  ])
    expect(text).toContain(expected);
  await sign(p, parent);
  await expect(p.locator("article")).toContainText("850.00");
  await go(p, "Invoices");
  await button(p, "Notify").click();
  await field(p, "Amount (ETB)").fill("100");
  await field(p, "Bank name").fill("Demo Bank");
  await field(p, "Bank reference").fill("REF" + tag);
  await save(p);
  await go(p, "Bank notifications");
  await expect(row(p, tag)).toContainText("Pending");
  await sign(p, "finance");
  await go(p, "Bank notifications");
  await button(row(p, tag), "Approve").click();
  await save(p, "Approve");
  await expect(row(p, tag)).toContainText("Approved");
  await go(p, "Student accounts");
  await field(p, "Search Student accounts").fill(number);
  await row(p, student).getByRole("link", { name: "Statement" }).click();
  await expect(p.locator("article")).toContainText("750.00");
  await expect(p.locator("article")).toContainText("Scholarship");
  await go(p, "Outstanding");
  await select(p, "Grade", grade);
  await select(p, "Term", term);
  await select(p, "Status", "Overdue");
  await expect(row(p, student)).toContainText("0900000000");
  const outstanding = p.waitForEvent("download");
  await button(p, "CSV").click();
  const balance = await readFile(await (await outstanding).path(), "utf8");
  expect(balance).toContain("750.00");
  expect(balance).not.toContain("Hana Bekele");
  await go(p, "Collections");
  const day = new Date().toLocaleDateString("sv-SE", {
    timeZone: "Africa/Addis_Ababa",
  });
  await field(p, "From").fill(day);
  await field(p, "Through").fill(day);
  await expect(row(p, student)).toBeVisible();
  const report = p.waitForEvent("download");
  await button(p, "CSV").click();
  const csv = await readFile(await (await report).path(), "utf8");
  expect(csv).toContain("Grand total");
  expect(csv).toContain(student);
  await field(p, "Through").fill("2000-01-01");
  await field(p, "From").fill("2000-01-01");
  await expect(p.locator("article")).toContainText("No payments found");
  expect(errors).toEqual([]);
});
test("F • household ownership through direct HTTP", async ({ request }) => {
  async function login(username) {
    const r = await request.post("/api/auth/login", {
      data: { username, password: pw },
    });
    expect(r.ok()).toBeTruthy();
    return { Authorization: "Bearer " + (await r.json()).token };
  }
  const guardian = await login("guardian");
  const { invoices } = await (
    await request.get("/api/dashboard", { headers: guardian })
  ).json();
  for (const username of ["parent", "student"]) {
    const r = await request.get("/api/invoices/" + invoices[0].invoiceId, {
      headers: await login(username),
    });
    expect(r.status()).toBe(404);
  }
});
test("Mobile access, invalid login, protected routes and dark theme", async ({
  page: p,
}) => {
  await p.setViewportSize({ width: 390, height: 844 });
  await p.goto("/users");
  await button(p, "Sign in").click();
  await expect(field(p, "Password")).toBeFocused();
  await field(p, "Password").fill("incorrect");
  await button(p, "Sign in").click();
  await expect(p.getByRole("alert")).toContainText("Invalid credentials");
  await field(p, "Username").fill("student");
  await field(p, "Password").fill(pw);
  await button(p, "Sign in").click();
  await expect(
    p.getByRole("heading", { name: "Linked students" }),
  ).toBeVisible();
  await expect(p.locator("nav")).not.toContainText("User accounts");
  await expect(p.locator("article")).toContainText("Hana Bekele");
  await expect(p.locator("article")).not.toContainText("Abel Bekele");
  await button(p, "Switch theme").click();
  await expect(p.locator("body")).toHaveClass("dark");
  await go(p, "Invoices");
  await button(p, "Details").first().click();
  await expect(p.locator("dialog")).toContainText("Tuition");
  await p.keyboard.press("Escape");
  expect(await p.evaluate(() => document.body.scrollWidth)).toBeLessThanOrEqual(
    390,
  );
  await button(p, "Sign out").click();
  await expect(button(p, "Sign in")).toBeVisible();
});
