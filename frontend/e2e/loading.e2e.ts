import { type Page } from "@playwright/test";
import { expect, logIn, state, test } from "./support";

/** Holds back matching requests until the returned function is called. */
async function hold(page: Page, url: string | RegExp) {
  let release = () => {};
  const released = new Promise<void>((resolve) => (release = resolve));
  await page.route(url, async (route) => {
    if (route.request().method() !== "OPTIONS") await released;
    await route.fallback();
  });
  return release;
}

test("the header stays while the session is checked", async ({ page }) => {
  await logIn(page);
  await page.goto(`/planner/${state().spareId}`);
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();

  const release = await hold(page, /\/auth\/refresh/);
  await page.goto("/home");
  const tabs = page.getByRole("navigation", { name: "Main" });
  await expect(tabs.getByRole("link")).toHaveCount(3);
  await expect(
    tabs.getByRole("link", { name: "Planner" }).locator("svg"),
  ).toHaveClass(/calendar/);
  await expect(page.getByLabel("Loading", { exact: true })).toBeVisible();

  release();
  await expect(page.getByRole("heading", { level: 1 })).toContainText(
    "Welcome",
  );
});

test("Home greets you before your timetables arrive", async ({ page }) => {
  await logIn(page);
  const release = await hold(page, /\/timetable$/);
  await page.goto("/home");
  await expect(
    page.getByRole("status", { name: "Loading timetables" }),
  ).toBeVisible();
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  await expect(
    page.getByRole("button", { name: "New timetable" }),
  ).toBeVisible();

  release();
  await expect(page.getByRole("heading", { level: 2 }).first()).toContainText(
    "Semester",
  );
});

for (const [path, field] of [
  ["/me", "Your name"],
  ["/settings", "More themes"],
]) {
  test(`${path} offers another try when it can't load`, async ({ page }) => {
    await logIn(page);
    await page.route(/\/profile\/me$/, (route) =>
      route.fulfill({ status: 400, body: "" }),
    );
    await page.goto(path);
    const retry = page.getByRole("button", { name: "Try again" });
    await expect(retry).toBeVisible();

    await page.unroute(/\/profile\/me$/);
    await retry.click();
    await expect(page.getByLabel(field)).toBeVisible();
    await expect(retry).toHaveCount(0);
  });
}
