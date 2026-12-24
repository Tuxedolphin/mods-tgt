import AxeBuilder from "@axe-core/playwright";
import type { Page } from "@playwright/test";
import { expect, logIn, state, test } from "./support";

const lessons = (page: Page) => page.locator("button[title*='·']");
const together = (page: Page) =>
  page.locator("button[title*=', You'], button[title*='You, ']");
const panel = (page: Page) =>
  page.getByRole("region", { name: /Find a better fit|Try it on/ });
const undo = (page: Page) =>
  page
    .getByRole("region", { name: "Notifications" })
    .getByRole("button", { name: "Undo" });

async function expectAccessible(page: Page) {
  // A dialog part-way through fading has too little contrast
  await page.waitForFunction(() =>
    document
      .getAnimations()
      .every((a) => !(a instanceof CSSTransition) || a.playState !== "running"),
  );
  const { violations } = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag22aa"])
    .analyze();
  expect(
    violations.filter((v) => v.impact === "serious" || v.impact === "critical"),
  ).toEqual([]);
}

test.beforeEach(async ({ page }) => {
  await logIn(page);
  await page.goto(`/planner/${state().fitId}`);
  await expect(lessons(page).first()).toBeVisible();
});

test("tries a better fit for everyone on the grid, applies it and undoes it", async ({
  page,
  browser,
}) => {
  const friendContext = await browser.newContext();
  const friend = await friendContext.newPage();
  await logIn(friend, state().friend.email);
  await friend.goto(`/planner/${state().fitId}`);
  await expect(lessons(friend).first()).toBeVisible();

  await expect(together(page)).toHaveCount(0);
  await page.getByRole("button", { name: "Better fit" }).click();
  await panel(page).getByRole("button", { name: "Everyone's" }).click();
  await expectAccessible(page);
  await panel(page).getByRole("button", { name: "Find a better fit" }).click();

  await expect(panel(page)).toContainText("3 classes together, up from 0", {
    timeout: 30_000,
  });
  await expect(
    page.locator("button[title*='suggested class']"),
  ).not.toHaveCount(0);
  await expect(lessons(page).first()).toBeDisabled();
  await expectAccessible(page);

  // The friend hears about it and can look, but nothing has changed yet
  await expect(together(friend)).toHaveCount(0);
  await friend.getByRole("button", { name: "See it" }).click();
  await expect(panel(friend)).toContainText("found this for everyone");
  await panel(friend).getByRole("button", { name: "Close better fit" }).click();

  await panel(page).getByRole("button", { name: "Apply" }).click();
  await expect(together(page)).toHaveCount(3);
  await expect(together(friend)).toHaveCount(3);
  await undo(page).click();
  await expect(together(page)).toHaveCount(0);
  await expect(together(friend)).toHaveCount(0);
  await friendContext.close();
});

test("a better fit for just me leaves the friend's classes alone", async ({
  page,
}) => {
  await page.getByRole("button", { name: "Better fit" }).click();
  await panel(page).getByText("Keep or skip other classes").click();
  await panel(page).getByLabel("CS2100 Laboratory").selectOption("Keep as is");
  await panel(page).getByRole("button", { name: "Find a better fit" }).click();

  await expect(panel(page)).toContainText("together, up from 0", {
    timeout: 30_000,
  });
  const list = panel(page).getByRole("list").first();
  await expect(list).not.toContainText("E2E friend");
  await expect(list).not.toContainText("LAB 05");

  await panel(page).getByRole("button", { name: "Close better fit" }).click();
  await expect(page.locator("button[title*='suggested class']")).toHaveCount(0);

  // Preferences are kept for next time
  await page.getByRole("button", { name: "Better fit" }).click();
  await expect(panel(page)).toContainText(
    "Keep or skip other classes (1 kept)",
  );
});

test("ignores lectures someone skips, in the search and in clash warnings", async ({
  page,
}) => {
  await page.goto(`/planner/${state().crowdedId}`);
  const clashes = page.getByRole("list", { name: "Clashes" });
  await expect(clashes).toContainText("CS2030S and MA2001");

  await page.getByRole("button", { name: "Better fit" }).click();
  const skip = panel(page).getByRole("button", {
    name: "Skip MA2001 Lecture",
  });
  await skip.click();
  await expect(skip).toHaveAttribute("aria-pressed", "true");
  await expectAccessible(page);
  await panel(page).getByRole("button", { name: "Find a better fit" }).click();
  await expect(panel(page)).toContainText(
    "Ignored, as you skip it: MA2001 lecture.",
    { timeout: 30_000 },
  );
  await panel(page).getByRole("button", { name: "Close better fit" }).click();
  await expect(clashes).not.toContainText("CS2030S and MA2001");

  // Still known after coming back
  await page.reload();
  await expect(clashes).toBeVisible();
  await expect(clashes).not.toContainText("CS2030S and MA2001");
});

test("time kept free shows for everyone, marks classes and can be undone", async ({
  page,
  context,
}) => {
  const other = await context.newPage();
  await other.goto(`/planner/${state().fitId}`);

  await page.getByRole("button", { name: "Keep free" }).click();
  const dialog = page.getByRole("dialog", { name: "Keep time free" });
  await dialog.getByRole("button", { name: "Keep free" }).click();
  await expect(dialog.getByRole("alert")).toHaveText("Pick at least one day.");
  await dialog.getByRole("button", { name: "Study session" }).click();
  await dialog.getByRole("button", { name: "Wednesday" }).click();
  await dialog.getByLabel("From").selectOption("13:00");
  await dialog.getByRole("button", { name: "Keep free" }).click();
  await expect(dialog.getByRole("listitem")).toHaveCount(1);
  await expectAccessible(page);
  await page.keyboard.press("Escape");

  for (const tab of [page, other]) {
    await expect(
      tab.getByRole("button", { name: /^Study session, 13:00–16:00/ }),
    ).toBeVisible();
    await expect(
      tab.locator("button[title*='runs into Study session']"),
    ).toHaveCount(1);
  }
  await expectAccessible(page);

  await page.getByRole("button", { name: /^Study session/ }).click({
    position: { x: 10, y: 100 },
  });
  const stop = dialog.getByRole("button", { name: /^Stop keeping/ });
  await stop.click();
  await expect(stop).toHaveCount(0);
  await page.keyboard.press("Escape");
  await expect(dialog).toBeHidden();
  await undo(page).click();
  await expect(
    other.getByRole("button", { name: /^Study session/ }),
  ).toBeVisible();

  await page.getByRole("button", { name: "Keep free" }).click();
  await stop.click();
  await expect(stop).toHaveCount(0);
});

test("one tap keeps a shared lunch hour free", async ({ page }) => {
  await page
    .getByRole("button", { name: /Lunch together/ })
    .first()
    .click();
  const lunch = page.getByRole("button", { name: /^Lunch, \d\d:\d\d/ });
  await expect(lunch).toBeVisible();
  await page.getByRole("button", { name: "Keep free" }).click();
  await page.getByRole("button", { name: /^Stop keeping Lunch/ }).click();
  await expect(lunch).toHaveCount(0);
});
