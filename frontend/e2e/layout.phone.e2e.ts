import { expect, logIn, state, test } from "./support";

const fitsScreen = (page: import("@playwright/test").Page) =>
  page.evaluate(
    () => document.documentElement.scrollWidth <= window.innerWidth,
  );

test("home lists timetables as cards without sideways scrolling", async ({
  page,
}) => {
  await logIn(page);
  await expect(page.locator("li.card").first()).toBeVisible();
  await expect(page.getByRole("table")).toBeHidden();
  expect(await fitsScreen(page)).toBe(true);
});

test("a crowded day stays readable and only the grid scrolls", async ({
  page,
}) => {
  await logIn(page);
  await page.goto(`/planner/${state().crowdedId}`);
  const lessons = page.locator("button[title*='·']");
  await expect(lessons).toHaveCount(20);
  const widths = await lessons.evaluateAll((els) =>
    els.map((e) => e.getBoundingClientRect().width),
  );
  expect(Math.min(...widths)).toBeGreaterThanOrEqual(40);
  expect(await fitsScreen(page)).toBe(true);
});
