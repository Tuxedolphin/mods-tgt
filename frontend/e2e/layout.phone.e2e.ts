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

test("a phone shows one crowded day at a time, readably", async ({ page }) => {
  await logIn(page);
  await page.goto(`/planner/${state().crowdedId}`);
  const monday = page
    .getByRole("group", { name: "Day" })
    .getByRole("button", { name: /^Mon/ });
  await monday.click();
  await expect(monday).toHaveAttribute("aria-pressed", "true");
  const lessons = page.locator("button[title*='·']");
  // Every class in the fixture meets on Monday; some also meet later in the week
  await expect(lessons).toHaveCount(15);
  const widths = await lessons.evaluateAll((els) =>
    els.map((e) => e.getBoundingClientRect().width),
  );
  expect(Math.min(...widths)).toBeGreaterThanOrEqual(40);
  expect(await fitsScreen(page)).toBe(true);
});
